// Finalize the PowerShell-built ZIP using the same checks as online validation.
import { existsSync, mkdirSync, readFileSync, renameSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { check, field, json, root, schema, validateEntry } from './catalog.mjs';
import { limit, readPackage, sha256 } from './package.mjs';

function cleanList(value) {
  if (!value) return [];
  const arr = Array.isArray(value) ? value : [value];
  return [...new Set(arr.map(v => String(v).trim()).filter(Boolean))];
}

function pack() {
  const tmp = process.argv[2];
  check(tmp && existsSync(tmp), 'Missing temporary archive path');
  const options = JSON.parse(readFileSync(0, 'utf8').replace(/^\uFEFF/, ''));
  const { arch } = options;
  check(statSync(tmp).size <= limit, 'Package exceeds 1 GiB');
  const data = readFileSync(tmp);
  const m = readPackage(data);
  const { id, version, name, names, runtime, entryKind, permissions } = m;
  field(version, schema.properties.releases.items.properties.version, 'plugin.json.version');
  if (['native_dsp', 'hybrid'].includes(runtime)) check(arch !== 'any', 'Specify -Arch x64 or arm64 for DLLs');
  if (runtime === 'declarative') check(arch === 'any', 'Use -Arch any for declarative plugins');
  if (m.arch) check(m.arch === arch, `plugin.json arch "${m.arch}" does not match -Arch "${arch}"`);

  const tag = `${id}-v${version}`, file = `${tag}-${arch}.srplugin`;
  const output = join(dirname(tmp), file);
  const digest = sha256(data);
  const path = root + `plugins/${id}/entry.json`;
  let draft;
  if (options.update) {
    const old = existsSync(path) ? json(path) : {};
    check(!old.id || old.id === id, 'Existing entry id mismatch');
    const official = options.official || old.official || false;
    const repo = options.repo || old.repo || (official ? 'https://github.com/kunkunkunQoQ/SonicRoute-Plugins' : '');
    check(repo, 'Provide -Repo https://github.com/<owner>/<repo> for community plugins');
    const previous = old.releases ?? [];
    const same = r => r.version === version && r.arch === arch;
    const url = `${repo.replace(/\/$/, '')}/releases/download/${tag}/${file}`;
    const notes = options.notes || previous.find(same)?.notes || '';
    const release = { version, arch, url, sha256: digest };
    if (notes) release.notes = notes;

    const cliEditions = cleanList(options.editions);
    const cliTags = cleanList(options.tags);
    const mergedNames = (old.names || names) ? { ...old.names, ...names } : undefined;
    const mergedSummaries = (old.summaries || m.descriptions) ? { ...m.descriptions, ...old.summaries } : undefined;

    draft = {
      id,
      official,
      ...(official && existsSync(root + 'official/' + id) ? { sourceDir: 'official/' + id } : old.sourceDir ? { sourceDir: old.sourceDir } : {}),
      name,
      ...(mergedNames && Object.keys(mergedNames).length ? { names: mergedNames } : {}),
      summary: options.summary || old.summary || m.description || '',
      ...(mergedSummaries && Object.keys(mergedSummaries).length ? { summaries: mergedSummaries } : {}),
      author: options.author || old.author || m.author || '',
      repo,
      license: options.license || old.license || '',
      category: options.category || old.category || '',
      runtime,
      entryKind,
      editions: cliEditions.length ? cliEditions : (m.editions ?? old.editions ?? ['Full', 'Lite']),
      minHostVersion: options.minHostVersion || m.minHostVersion || old.minHostVersion || '2.20',
      permissions,
      ...(cliTags.length ? { tags: cliTags } : old.tags ? { tags: old.tags } : {}),
      releases: [release, ...previous.filter(r => !same(r))]
    };
    validateEntry(draft, id);
  }
  renameSync(tmp, output);
  console.log(`${output}\nTag: ${tag}\nSHA-256: ${digest}`);
  if (draft) {
    mkdirSync(dirname(path), { recursive: true });
    writeFileSync(path, JSON.stringify(draft, null, 2) + '\n');
    console.log(`Draft: ${path}`);
    console.log('Next: publish the .srplugin under the tag above, then run:');
    console.log('  node scripts/render-readme.mjs');
    console.log(`  node scripts/validate.mjs --online --id ${id}`);
  }
}

try { pack(); } catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}
