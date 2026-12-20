// Finalize the PowerShell-built ZIP using the same checks as online validation.
import { existsSync, mkdirSync, readFileSync, renameSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { check, json, root, validateEntry } from './catalog.mjs';
import { limit, readPackage, sha256 } from './package.mjs';

function pack() {
  const tmp = process.argv[2];
  const options = JSON.parse(readFileSync(0, 'utf8'));
  const { arch } = options;
  check(statSync(tmp).size <= limit, 'Package exceeds 1 GiB');
  const data = readFileSync(tmp);
  const { id, version, name, names, runtime, entryKind, permissions } = readPackage(data);
  if (['native_dsp', 'hybrid'].includes(runtime)) check(arch !== 'any', 'Specify -Arch x64 or arm64 for DLLs');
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
    const previous = old.releases ?? [];
    const same = r => r.version === version && r.arch === arch;
    const url = `${repo.replace(/\/$/, '')}/releases/download/${tag}/${file}`;
    const notes = options.notes || previous.find(same)?.notes || '';
    draft = {
      editions: ['Full', 'Lite'], minHostVersion: '2.20', tags: [], ...old,
      id, official, name, runtime, entryKind, permissions, repo,
      releases: [{ version, arch, url, sha256: digest, notes }, ...previous.filter(r => !same(r))]
    };
    if (names) draft.names = { ...old.names, ...names };
    if (official && existsSync(root + 'official/' + id)) draft.sourceDir = 'official/' + id;
    for (const key of ['summary', 'author', 'license', 'category', 'minHostVersion']) {
      if (options[key]) draft[key] = options[key];
    }
    validateEntry(draft, id);
  }
  renameSync(tmp, output);
  console.log(`${output}\nTag: ${tag}\nSHA-256: ${digest}`);
  if (draft) {
    mkdirSync(dirname(path), { recursive: true });
    writeFileSync(path, JSON.stringify(draft, null, 2) + '\n');
    console.log(`Draft: ${path}`);
  }
}

try { pack(); } catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}
