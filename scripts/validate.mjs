import { execFileSync } from 'node:child_process';
import { closeSync, existsSync, lstatSync, openSync, readdirSync, readSync } from 'node:fs';
import { check, compareVersions, entries, featuredEntries, latest, root } from './catalog.mjs';
import { checkDirectory, limit, readPackage, sha256 } from './package.mjs';

function checkFiles() {
  // Include forced additions even when the extension is ignored; skip unstaged deletions.
  const deleted = new Set(execFileSync('git', ['ls-files', '-z', '--deleted'], { cwd: root, encoding: 'utf8' }).split('\0').filter(Boolean));
  const paths = execFileSync('git', ['ls-files', '-z', '--cached', '--others', '--exclude-standard'], { cwd: root, encoding: 'utf8' });
  const binary = /\.(exe|dll|srplugin|zip|7z|rar|tar|gz|xz|bz2|msi|msix\w*|appx\w*|nupkg|cab|sys|so|dylib|a|lib|obj|o|exp|pdb|ilk|bin|py[co]|class|jar|wasm)$/i;
  for (const path of paths.split('\0').filter(Boolean)) {
    if (deleted.has(path)) continue;
    check(!binary.test(path), `Release/build artifact in Git: ${path}`);
    const file = root + path;
    check(lstatSync(file).isFile(), `Expected regular file: ${path}`);
    const fd = openSync(file, 'r'), header = Buffer.alloc(8);
    try { readSync(fd, header); } finally { closeSync(fd); }
    check(!/^(MZ|PK\x03\x04|PK\x05\x06|\x7fELF|7z\xbc\xaf|Rar!|\x1f\x8b)/.test(header.toString('latin1')), `Binary package in Git: ${path}`);
  }
}

function checkTemplatesAndOfficial(list) {
  const byId = new Map(list.map(e => [e.id, e]));
  let templateCount = 0;
  for (const name of readdirSync(root + 'templates').sort()) {
    const dir = root + 'templates/' + name;
    if (!lstatSync(dir).isDirectory()) continue;
    checkDirectory(dir, { allowMissingBinaries: true });
    templateCount++;
  }
  let officialCount = 0;
  for (const name of readdirSync(root + 'official').sort()) {
    if (name === '.gitkeep') continue;
    const dir = root + 'official/' + name;
    check(lstatSync(dir).isDirectory(), `Expected directory in official/: ${name}`);
    if (!existsSync(dir + '/plugin.json')) continue;
    const m = checkDirectory(dir, { allowMissingBinaries: true });
    check(m.id === name, `official/${name}/plugin.json id mismatch: ${m.id}`);
    const entry = byId.get(name);
    if (entry) {
      check(entry.official && entry.sourceDir === `official/${name}`, `official/${name}: entry must be marked official with matching sourceDir`);
      check(m.runtime === entry.runtime && m.entryKind === entry.entryKind, `official/${name}: runtime/entryKind disagrees with entry.json`);
      check(m.permissions.toSorted().join() === entry.permissions.toSorted().join(), `official/${name}: permissions disagree with entry.json`);
      check(m.version === entry.releases[0].version, `official/${name}: version ${m.version} disagrees with latest entry.json release ${entry.releases[0].version}`);
    }
    officialCount++;
  }
  return { templateCount, officialCount };
}

async function sleep(ms) {
  await new Promise(resolve => setTimeout(resolve, ms));
}

async function downloadOnce(url) {
  const signal = AbortSignal.timeout(120_000);
  for (let redirects = 0; redirects <= 5; redirects++) {
    check(new URL(url).protocol === 'https:', 'Expected HTTPS, including redirects');
    const res = await fetch(url, {
      redirect: 'manual',
      signal,
      headers: { 'User-Agent': 'SonicRoute-Plugins-Validator/1.0' }
    });
    if ([301, 302, 303, 307, 308].includes(res.status) && res.headers.has('location')) {
      await res.body?.cancel();
      url = new URL(res.headers.get('location'), url);
      continue;
    }
    if ([429, 500, 502, 503, 504].includes(res.status)) {
      await res.body?.cancel();
      const err = new Error(`Download failed: HTTP ${res.status}`);
      err.retryable = true;
      throw err;
    }
    check(res.ok, `Download failed: HTTP ${res.status}`);
    check(res.body, 'Empty download body');
    const chunks = [];
    let size = 0;
    for await (const chunk of res.body) {
      size += chunk.length;
      check(size <= limit, 'Download exceeds 1 GiB');
      chunks.push(chunk);
    }
    return Buffer.concat(chunks);
  }
  throw new Error('Too many redirects');
}

async function download(url) {
  let lastError;
  for (let attempt = 1; attempt <= 3; attempt++) {
    try {
      return await downloadOnce(url);
    } catch (error) {
      lastError = error;
      const retryable = error.retryable || error.name === 'TypeError' || error.name === 'TimeoutError';
      if (!retryable || attempt === 3) throw error;
      await sleep(attempt * 1500);
    }
  }
  throw lastError;
}

async function verify(entry, release) {
  console.log(`Checking ${entry.id} v${release.version} ${release.arch}`);
  const zip = await download(release.url);
  check(sha256(zip) === release.sha256.toLowerCase(), 'SHA-256 mismatch');
  const m = readPackage(zip);
  for (const key of ['id', 'runtime', 'entryKind']) check(m[key] === entry[key], `plugin.json: ${key} mismatch`);
  check(m.version === release.version, 'plugin.json: version mismatch');
  check(m.permissions.toSorted().join() === entry.permissions.toSorted().join(), 'plugin.json: permissions mismatch');
  if (m.arch) check(m.arch === release.arch, `plugin.json: arch "${m.arch}" mismatches release arch "${release.arch}"`);
  if (m.editions) {
    check(m.editions.toSorted().join() === entry.editions.toSorted().join(),
      `plugin.json: editions [${m.editions.join(', ')}] mismatch entry.json [${entry.editions.join(', ')}]`);
  }
  if (m.minHostVersion) {
    check(compareVersions(entry.minHostVersion, m.minHostVersion) >= 0,
      `entry.json minHostVersion (${entry.minHostVersion}) is lower than plugin.json minHostVersion (${m.minHostVersion})`);
  }
}

function parseArgs(argv) {
  const opts = { online: false, ids: [], changed: null };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === '--online') opts.online = true;
    else if (a === '--id') {
      check(i + 1 < argv.length, '--id requires a plugin id');
      opts.ids.push(argv[++i]);
    } else if (a === '--changed') {
      check(i + 1 < argv.length, '--changed requires a git base ref');
      opts.changed = argv[++i];
    } else {
      throw new Error(`Unknown option: ${a}`);
    }
  }
  return opts;
}

function selectOnlineTargets(list, opts) {
  let ids = null;
  if (opts.ids.length > 0) ids = new Set(opts.ids);
  if (opts.changed) {
    const diff = execFileSync('git', ['diff', '--name-only', `${opts.changed}...HEAD`], { cwd: root, encoding: 'utf8' });
    const changedIds = new Set();
    for (const line of diff.split(/\r?\n/)) {
      const match = /^plugins\/([^/]+)\/entry\.json$/.exec(line.trim());
      if (match) changedIds.add(match[1]);
    }
    ids = ids ? new Set([...ids, ...changedIds]) : changedIds;
  }
  if (!ids) return list;
  for (const id of opts.ids) check(list.some(e => e.id === id), `Unknown plugin id: ${id}`);
  return list.filter(e => ids.has(e.id));
}

try {
  const opts = parseArgs(process.argv.slice(2));
  checkFiles();
  const list = entries();
  const featured = featuredEntries(list);
  const { templateCount, officialCount } = checkTemplatesAndOfficial(list);
  let checkedOnline = 0;
  if (opts.online) {
    const targets = selectOnlineTargets(list, opts);
    for (const entry of targets) {
      for (const release of latest(entry)) {
        await verify(entry, release);
        checkedOnline++;
      }
    }
  }
  const mode = opts.online ? `online: ${checkedOnline} asset(s)` : 'offline';
  console.log(`Validated ${list.length} plugin(s), ${featured.length} featured, ${templateCount} template(s), ${officialCount} official source(s) (${mode}).`);
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}
