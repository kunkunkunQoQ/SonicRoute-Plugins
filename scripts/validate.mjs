import { execFileSync } from 'node:child_process';
import { closeSync, lstatSync, openSync, readSync } from 'node:fs';
import { check, entries, featuredEntries, latest, root } from './catalog.mjs';
import { limit, readPackage, sha256 } from './package.mjs';

function checkFiles() {
  // Include forced additions even when the extension is ignored.
  const paths = execFileSync('git', ['ls-files', '-z', '--cached', '--others', '--exclude-standard'], { cwd: root, encoding: 'utf8' });
  const binary = /\.(exe|dll|srplugin|zip|7z|rar|tar|gz|xz|bz2|msi|msix\w*|appx\w*|nupkg|cab|sys|so|dylib|a|lib|obj|o|exp|pdb|ilk|bin|py[co]|class|jar|wasm)$/i;
  for (const path of paths.split('\0').filter(Boolean)) {
    check(!binary.test(path), `Release/build artifact in Git: ${path}`);
    const file = root + path;
    check(lstatSync(file).isFile(), `Expected regular file: ${path}`);
    const fd = openSync(file, 'r'), header = Buffer.alloc(8);
    try { readSync(fd, header); } finally { closeSync(fd); }
    check(!/^(MZ|PK\x03\x04|PK\x05\x06|\x7fELF|7z\xbc\xaf|Rar!|\x1f\x8b)/.test(header.toString('latin1')), `Binary package in Git: ${path}`);
  }
}

async function download(url) {
  const signal = AbortSignal.timeout(120_000);
  for (let redirects = 0; redirects <= 5; redirects++) {
    check(new URL(url).protocol === 'https:', 'Expected HTTPS, including redirects');
    const res = await fetch(url, { redirect: 'manual', signal });
    if ([301, 302, 303, 307, 308].includes(res.status) && res.headers.has('location')) {
      await res.body?.cancel();
      url = new URL(res.headers.get('location'), url);
      continue;
    }
    check(res.ok, `Download failed: HTTP ${res.status}`);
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

async function verify(entry, release) {
  console.log(`Checking ${entry.id} v${release.version} ${release.arch}`);
  const zip = await download(release.url);
  check(sha256(zip) === release.sha256.toLowerCase(), 'SHA-256 mismatch');
  const m = readPackage(zip);
  for (const key of ['id', 'runtime', 'entryKind']) check(m[key] === entry[key], `plugin.json: ${key} mismatch`);
  check(m.version === release.version, 'plugin.json: version mismatch');
  check(m.permissions.toSorted().join() === entry.permissions.toSorted().join(), 'plugin.json: permissions mismatch');
}

try {
  checkFiles();
  const list = entries();
  const featured = featuredEntries(list);
  const online = process.argv.includes('--online');
  if (online) for (const entry of list) for (const release of latest(entry)) await verify(entry, release);
  console.log(`Validated ${list.length} plugin(s), ${featured.length} featured (${online ? 'online' : 'offline'}).`);
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}
