import { createHash } from 'node:crypto';
import { extname } from 'node:path';
import { inflateRawSync } from 'node:zlib';
import { check, checkRuntime, field, nodeKinds, schema } from './catalog.mjs';

export const limit = 1024 ** 3;
export const sha256 = data => createHash('sha256').update(data).digest('hex');
const manifestLimit = 1024 ** 2;

// Standard ZIP central directory. Only inflate the root manifest, never extract files.
export function readPackage(zip) {
  check(zip.length <= limit, 'Package exceeds 1 GiB');
  const u16 = i => zip.readUInt16LE(i);
  const u32 = i => zip.readUInt32LE(i);
  let end = zip.length - 22;
  while (end >= Math.max(0, zip.length - 65557) &&
    (u32(end) !== 0x06054b50 || end + 22 + u16(end + 20) !== zip.length)) end--;
  check(end >= Math.max(0, zip.length - 65557) && u32(end + 4) === 0, 'Invalid ZIP directory');
  const count = u16(end + 10);
  let pos = u32(end + 16);
  check(count <= 4096 && pos + u32(end + 12) === end, 'Invalid or unsupported ZIP');
  const files = new Set();
  let manifest, total = 0;
  for (let i = 0; i < count; i++) {
    check(u32(pos) === 0x02014b50, 'Invalid ZIP entry');
    const size = u32(pos + 24), packed = u32(pos + 20), method = u16(pos + 10);
    const offset = u32(pos + 42), nameEnd = pos + 46 + u16(pos + 28);
    const name = zip.toString('utf8', pos + 46, nameEnd).replaceAll('\\', '/');
    pos = nameEnd + u16(pos + 30) + u16(pos + 32);
    total += size;
    const parts = name.replace(/\/$/, '').split('/');
    check(total <= limit && parts.length <= 12 && parts.every(s => s && !/[:~\0]|[. ]$/.test(s)), 'Invalid ZIP size or path');
    if (name.endsWith('/')) continue;
    check(!files.has(name.toLowerCase()), `Duplicate ZIP path: ${name}`);
    files.add(name.toLowerCase());
    if (name !== 'plugin.json') continue;
    check(size <= manifestLimit && (method === 0 || method === 8) && u32(offset) === 0x04034b50, 'Invalid plugin.json');
    const start = offset + 30 + u16(offset + 26);
    const data = start + u16(offset + 28);
    check(zip.toString('utf8', offset + 30, start) === name && data + packed <= end, 'Invalid manifest offset');
    const bytes = zip.subarray(data, data + packed);
    const raw = method === 0 ? bytes : inflateRawSync(bytes, { maxOutputLength: manifestLimit });
    check(raw.length === size, 'Invalid plugin.json size');
    manifest = JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(raw));
  }
  check(pos === end && manifest?.api === 1, 'Expected root plugin.json with api 1');
  return checkManifest(manifest, files);
}

function checkManifest(m, files) {
  const { runtime, entry, dspEntry, driver, installer, permissions } = m;
  const declarative = runtime === 'declarative';
  check(declarative || typeof entry === 'string', 'Missing plugin.json entry');
  const kind = declarative ? 'declarative' : extname(entry).slice(1).toLowerCase();
  const entryKind = runtime === 'hybrid' ? kind + '+dll' : kind;
  const fields = schema.properties;
  for (const key of ['id', 'name', 'runtime', 'permissions']) field(m[key], fields[key], key);
  if (m.names) field(m.names, fields.names, 'names');
  field(m.version, fields.releases.items.properties.version, 'version');
  field(entryKind, fields.entryKind, 'entryKind');
  checkRuntime({ runtime, entryKind, permissions });
  check(declarative ? !entry && (m.ui?.theme || m.ui?.views?.length || m.ui?.hotkeys?.length || Object.keys(m.ui?.events ?? {}).length)
    : !m.ui && entry, 'Check ui and entry');
  check(runtime === 'hybrid' ? /\.dll$/i.test(dspEntry) : !dspEntry, 'Check dspEntry');
  if (m.interpreter) check(kind === 'ps1' && ['pwsh', 'powershell'].includes(m.interpreter), 'Check interpreter');
  check(!(driver && installer) && (!!(driver || installer) === permissions.includes('driver_installer')), 'Check driver installer');
  if (driver || installer) check(/\.exe$/i.test(driver || installer) && (driver || installer).toLowerCase() !== entry.toLowerCase(), 'Expected a separate installer EXE');
  for (const file of [entry, dspEntry, driver, installer].filter(Boolean)) {
    check(files.has(file.replaceAll('\\', '/').toLowerCase()), `Missing file: ${file}`);
  }
  const nodes = m.nodes ?? (declarative ? [] : null);
  check(Array.isArray(nodes) && nodes.length <= 256 && new Set(nodes.map(n => n.id)).size === nodes.length, 'Check nodes');
  for (const node of nodes) {
    field(node.id, fields.id, 'node.id');
    field(node.name, fields.name, 'node.name');
    check(nodeKinds.includes(node.kind), `Unknown node kind: ${node.kind}`);
  }
  check(nodeKinds.every(k => permissions.includes(k) === nodes.some(n => n.kind === k)) &&
    nodes.filter(n => n.kind === 'audio_dsp').length <= 1, 'Nodes and permissions disagree');
  return { ...m, entryKind };
}
