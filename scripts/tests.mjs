import test from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { cpSync, mkdtempSync, mkdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { deflateRawSync } from 'node:zlib';
import {
  compareVersions, isIdentifier, isPublicHttpsUrl, isSafeSegment,
  parseVersion, root, validateEntry
} from './catalog.mjs';
import { checkDirectory, checkManifest, readPackage } from './package.mjs';
import { render } from './render-readme.mjs';

function crc32(buf) {
  let c = 0xffffffff;
  for (let i = 0; i < buf.length; i++) {
    c ^= buf[i];
    for (let k = 0; k < 8; k++) c = (c >>> 1) ^ (0xedb88320 & -(c & 1));
  }
  return (c ^ 0xffffffff) >>> 0;
}

function makeZip(items) {
  const locals = [];
  const centrals = [];
  let offset = 0;
  for (const item of items) {
    const nameBuf = Buffer.from(item.name, 'utf8');
    const raw = Buffer.isBuffer(item.data) ? item.data : Buffer.from(item.data ?? '', 'utf8');
    const method = item.deflate ? 8 : 0;
    const body = method === 8 ? deflateRawSync(raw) : raw;
    const flags = item.flags ?? 0;
    const extAttr = item.extAttr ?? 0;
    const crc = crc32(raw);

    const local = Buffer.alloc(30);
    local.writeUInt32LE(0x04034b50, 0);
    local.writeUInt16LE(20, 4);
    local.writeUInt16LE(flags, 6);
    local.writeUInt16LE(method, 8);
    local.writeUInt32LE(crc, 14);
    local.writeUInt32LE(body.length, 18);
    local.writeUInt32LE(raw.length, 22);
    local.writeUInt16LE(nameBuf.length, 26);
    locals.push(local, nameBuf, body);

    const central = Buffer.alloc(46);
    central.writeUInt32LE(0x02014b50, 0);
    central.writeUInt16LE(20, 4);
    central.writeUInt16LE(20, 6);
    central.writeUInt16LE(flags, 8);
    central.writeUInt16LE(method, 10);
    central.writeUInt32LE(crc, 16);
    central.writeUInt32LE(body.length, 20);
    central.writeUInt32LE(raw.length, 24);
    central.writeUInt16LE(nameBuf.length, 28);
    central.writeUInt32LE(extAttr, 38);
    central.writeUInt32LE(offset, 42);
    centrals.push(central, nameBuf);

    offset += local.length + nameBuf.length + body.length;
  }
  const cdBuf = Buffer.concat(centrals);
  const eocd = Buffer.alloc(22);
  eocd.writeUInt32LE(0x06054b50, 0);
  eocd.writeUInt16LE(items.length, 8);
  eocd.writeUInt16LE(items.length, 10);
  eocd.writeUInt32LE(cdBuf.length, 12);
  eocd.writeUInt32LE(offset, 16);
  return Buffer.concat([...locals, cdBuf, eocd]);
}

function baseEntry(overrides = {}) {
  return {
    id: 'demo.plugin',
    official: false,
    name: 'Demo Plugin',
    summary: 'A clean test plugin for SonicRoute 2.20+.',
    author: 'Tester',
    repo: 'https://github.com/example/demo-plugin',
    license: 'MIT',
    category: 'utilities',
    runtime: 'process',
    entryKind: 'py',
    editions: ['Full', 'Lite'],
    minHostVersion: '2.20',
    permissions: ['osd.show'],
    releases: [
      {
        version: '1.0.0',
        arch: 'any',
        url: 'https://github.com/example/demo-plugin/releases/download/demo.plugin-v1.0.0/demo.plugin-v1.0.0-any.srplugin',
        sha256: 'a'.repeat(64)
      }
    ],
    ...overrides
  };
}

test('catalog version, identifier, segment, and URL guards', () => {
  assert.deepEqual(parseVersion('2.20'), [2, 20, 0, 0]);
  assert.deepEqual(parseVersion('2.20.1-beta'), [2, 20, 1, 0]);
  assert.equal(parseVersion('abc'), null);
  assert.ok(compareVersions('2.20', '2.11') > 0);
  assert.ok(compareVersions('2.20.1', '2.20') > 0);

  assert.equal(isIdentifier('endpoint.mirror.tap'), true);
  assert.equal(isIdentifier('con.plugin'), false);
  assert.equal(isIdentifier('bad..id'), false);
  assert.equal(isIdentifier('bad.'), false);
  assert.equal(isIdentifier('Upper'), false);

  assert.equal(isSafeSegment('main.py'), true);
  assert.equal(isSafeSegment('CON'), false);
  assert.equal(isSafeSegment('com1.txt'), false);
  assert.equal(isSafeSegment('LPT¹'), false);
  assert.equal(isSafeSegment('short~1.exe'), false);
  assert.equal(isSafeSegment('bad '), false);
  assert.equal(isSafeSegment('bad.'), false);
  assert.equal(isSafeSegment('bad\u202Ename.txt'), false);

  assert.equal(isPublicHttpsUrl('https://github.com/kunkunkunQoQ/SonicRoute-Plugins', { allowQueryOrHash: false }), true);
  assert.equal(isPublicHttpsUrl('http://github.com/a/b'), false);
  assert.equal(isPublicHttpsUrl('https://localhost/a.srplugin'), false);
  assert.equal(isPublicHttpsUrl('https://127.0.0.1/a.srplugin'), false);
  assert.equal(isPublicHttpsUrl('https://[::1]/a.srplugin'), false);
  assert.equal(isPublicHttpsUrl('https://user:pass@github.com/a/b'), false);
  assert.equal(isPublicHttpsUrl('https://github.com/a/b?x=1', { allowQueryOrHash: false }), false);
});

test('catalog validateEntry enforces 2.20 compatibility and security rules', () => {
  assert.doesNotThrow(() => validateEntry(baseEntry(), 'demo.plugin'));

  assert.throws(() => validateEntry(baseEntry({ minHostVersion: '2.19' }), 'demo.plugin'), /at least 2\.20/);
  assert.throws(() => validateEntry(baseEntry({
    runtime: 'native_dsp', entryKind: 'dll', permissions: ['audio_dsp'],
    releases: [{ version: '1.0.0', arch: 'any', url: 'https://example.com/a.srplugin', sha256: 'a'.repeat(64) }]
  }), 'demo.plugin'), /x64 or arm64/);

  assert.throws(() => validateEntry(baseEntry({
    runtime: 'declarative', entryKind: 'declarative', permissions: ['ui.page'],
    releases: [{ version: '1.0.0', arch: 'x64', url: 'https://example.com/a.srplugin', sha256: 'a'.repeat(64) }]
  }), 'demo.plugin'), /arch "any"/);

  assert.throws(() => validateEntry(baseEntry({
    releases: [
      { version: '1.1.0', arch: 'x64', url: 'https://example.com/a.srplugin', sha256: 'a'.repeat(64) },
      { version: '1.0.0', arch: 'x64', url: 'https://example.com/b.srplugin', sha256: 'b'.repeat(64) },
      { version: '1.1.0', arch: 'arm64', url: 'https://example.com/c.srplugin', sha256: 'c'.repeat(64) }
    ]
  }), 'demo.plugin'), /grouped together/);

  assert.throws(() => validateEntry(baseEntry({ official: true }), 'demo.plugin'), /official repository/);
  assert.throws(() => validateEntry(baseEntry({ name: 'Evil\u202EName' }), 'demo.plugin'), /disallowed control or format/);
  assert.throws(() => validateEntry(baseEntry({ permissions: ['control', 'control.read'] }), 'demo.plugin'), /Conflicting control/);
  assert.throws(() => validateEntry(baseEntry({ permissions: ['driver_installer'] }), 'demo.plugin'), /requires audio_sink/);
});

test('package readPackage enforces BOM, strict fields, metadata, and ZIP security', () => {
  const validManifest = {
    api: 1,
    id: 'demo.proc',
    name: 'Demo Proc',
    version: '1.0.0',
    minHostVersion: '2.20',
    editions: ['Full'],
    arch: 'any',
    description: 'Valid process plugin',
    author: 'Author',
    homepage: 'https://github.com/example/demo',
    runtime: 'process',
    entry: 'main.py',
    permissions: ['osd.show', 'audio_sink'],
    nodes: [{ id: 'tap', kind: 'audio_sink', name: 'Tap', internal: true, preFader: true }],
    settingsSchema: [
      { key: 'mode', name: 'Mode', choices: ['A', 'B'], default: 'A' },
      { key: 'gain', name: 'Gain', type: 'int', min: -120, max: 120, scale: 10, unit: 'dB', default: -25 },
      { key: 'enabled', name: 'Enabled', type: 'bool', default: true },
      { key: 'out', name: 'Output', type: 'string', maxLength: 64, picker: 'folder', default: '' }
    ]
  };
  const okZip = makeZip([
    { name: 'plugin.json', data: JSON.stringify(validManifest), deflate: true },
    { name: 'main.py', data: 'print("ok")\n' }
  ]);
  const parsed = readPackage(okZip);
  assert.equal(parsed.id, 'demo.proc');
  assert.equal(parsed.entryKind, 'py');

  // UTF-8 BOM must be rejected (matches .NET JsonSerializer.Deserialize(byte[])).
  const bomBuf = Buffer.concat([Buffer.from([0xef, 0xbb, 0xbf]), Buffer.from(JSON.stringify(validManifest), 'utf8')]);
  assert.throws(() => readPackage(makeZip([
    { name: 'plugin.json', data: bomBuf },
    { name: 'main.py', data: '' }
  ])), /without BOM/);

  // Unknown manifest field ($schema) must be rejected.
  assert.throws(() => readPackage(makeZip([
    { name: 'plugin.json', data: JSON.stringify({ ...validManifest, $schema: 'schema/plugin.schema.json' }) },
    { name: 'main.py', data: '' }
  ])), /unknown field "\$schema"/);

  // Empty interpreter string must be rejected.
  assert.throws(() => readPackage(makeZip([
    { name: 'plugin.json', data: JSON.stringify({ ...validManifest, interpreter: '' }) },
    { name: 'main.py', data: '' }
  ])), /Invalid interpreter/);

  // Encrypted ZIP entry rejected.
  assert.throws(() => readPackage(makeZip([
    { name: 'plugin.json', data: JSON.stringify(validManifest), flags: 1 },
    { name: 'main.py', data: '' }
  ])), /Encrypted/);

  // Unix symlink external attribute rejected.
  assert.throws(() => readPackage(makeZip([
    { name: 'plugin.json', data: JSON.stringify(validManifest) },
    { name: 'main.py', data: 'target', extAttr: 0xa1ed0000 }
  ])), /Symlinks/);

  // Windows reparse point external attribute rejected.
  assert.throws(() => readPackage(makeZip([
    { name: 'plugin.json', data: JSON.stringify(validManifest) },
    { name: 'main.py', data: '', extAttr: 0x0400 }
  ])), /Symlinks/);

  // Case-insensitive directory/file collision rejected.
  assert.throws(() => readPackage(makeZip([
    { name: 'plugin.json', data: JSON.stringify(validManifest) },
    { name: 'main.py', data: '' },
    { name: 'Assets/', data: '' },
    { name: 'assets', data: 'conflict' }
  ])), /colliding ZIP path/);

  // Reserved Windows device name rejected.
  assert.throws(() => readPackage(makeZip([
    { name: 'plugin.json', data: JSON.stringify(validManifest) },
    { name: 'main.py', data: '' },
    { name: 'sub/CON.txt', data: 'nope' }
  ])), /Invalid ZIP size or path/);
});

test('package checkManifest validates declarative UI actions, cycles, and DSP automation', () => {
  const decl = {
    api: 1,
    id: 'demo.decl',
    name: 'Declarative',
    version: '1.0.0',
    runtime: 'declarative',
    permissions: ['ui.page', 'osd.show', 'events.subscribe'],
    ui: {
      views: [{ id: 'home', slot: 'main.sidebar', root: { type: 'text', text: 'Hi' } }],
      actions: {
        a: { type: 'sequence', args: ['b'] },
        b: { type: 'sequence', args: ['a'] }
      },
      events: { volume: 'a' }
    }
  };
  assert.throws(() => checkManifest(decl, new Set(['plugin.json'])), /cycle/);

  const badSlot = {
    ...decl,
    permissions: ['osd.show'],
    ui: { views: [{ id: 'home', slot: 'main.sidebar', root: { type: 'text', text: 'Hi' } }] }
  };
  assert.throws(() => checkManifest(badSlot, new Set(['plugin.json'])), /missing permission "ui\.page"/);

  const badAuto = {
    api: 1,
    id: 'demo.dsp',
    name: 'DSP',
    version: '1.0.0',
    runtime: 'native_dsp',
    entry: 'fx.dll',
    permissions: ['audio_dsp'],
    nodes: [{
      id: 'fx', kind: 'audio_dsp', name: 'FX',
      automation: [{ key: 'gain', points: [[100, 10], [200, 50]] }]
    }]
  };
  assert.throws(() => checkManifest(badAuto, new Set(['plugin.json', 'fx.dll'])), /first timestamp must be 0/);
});

test('render-readme avoids dead anchor links for empty categories and escapes Markdown', () => {
  const list = [baseEntry({ name: 'Test | [Pipe] *Bold*', summary: 'Uses `code` & <tags>' })];
  const mdZh = render('zh-CN', list, []);
  assert.ok(!mdZh.includes('#cat-audio-dsp'), 'empty category should not produce a dead anchor link');
  assert.ok(mdZh.includes('🎛️ 音频与 DSP (0)'));
  assert.ok(mdZh.includes('🛠️ [实用工具](#cat-utilities) (1)'));
  assert.ok(mdZh.includes('<a name="cat-utilities"></a>'));
  assert.ok(mdZh.includes('Test &#124; &#91;Pipe&#93; &#42;Bold&#42;'));
  assert.ok(mdZh.includes('Uses &#96;code&#96; &#38; &#60;tags&#62;'));

  const mdEn = render('en-US', list, [{ entry: list[0], reason: { 'en-US': 'Clean starter' } }]);
  assert.ok(mdEn.includes("Why it's featured"));
  assert.ok(mdEn.includes('Clean starter'));
});

test('all starter templates and official sources pass checkDirectory', () => {
  for (const dir of [
    'templates/declarative-theme',
    'templates/script-python',
    'templates/script-powershell',
    'templates/script-node',
    'templates/native-dsp-c',
    'templates/hybrid-template',
    'official/endpoint.mirror.tap'
  ]) {
    const m = checkDirectory(join(root, dir), { allowMissingBinaries: true });
    assert.equal(m.api, 1);
  }
});

test('verify-plugin CLI and PowerShell pack-plugin end-to-end', () => {
  const out = execFileSync(process.execPath, [join(root, 'scripts/verify-plugin.mjs'), join(root, 'templates/declarative-theme')], {
    encoding: 'utf8'
  });
  assert.match(out, /OK .*declarative-theme/);
  assert.match(out, /starter\.declarative-theme/);

  const work = mkdtempSync(join(tmpdir(), 'sr-plugins-test-'));
  try {
    const src = join(work, 'src');
    const dist = join(work, 'dist');
    cpSync(join(root, 'templates/declarative-theme'), src, { recursive: true });
    mkdirSync(join(src, '.git'));
    writeFileSync(join(src, '.git/HEAD'), 'ref: refs/heads/main\n');

    // Directory check ignores .git cleanly.
    const checked = checkDirectory(src);
    assert.equal(checked.id, 'starter.declarative-theme');

    if (process.platform === 'win32') {
      const psOut = execFileSync('powershell.exe', [
        '-NoLogo', '-NoProfile', '-ExecutionPolicy', 'Bypass',
        '-File', join(root, 'scripts/pack-plugin.ps1'),
        '-BuildDir', src, '-Arch', 'any', '-OutputDir', dist,
        '-Summary', '中文简介验证'
      ], { encoding: 'utf8' });
      assert.match(psOut, /Tag: starter\.declarative-theme-v1\.0\.0/);
      assert.match(psOut, /SHA-256: [0-9a-f]{64}/);
      const pkg = join(dist, 'starter.declarative-theme-v1.0.0-any.srplugin');
      const verifyOut = execFileSync(process.execPath, [join(root, 'scripts/verify-plugin.mjs'), pkg], { encoding: 'utf8' });
      assert.match(verifyOut, /SHA-256: [0-9a-f]{64}/);

      // Packing a declarative plugin with -Arch x64 must fail.
      assert.throws(() => execFileSync('powershell.exe', [
        '-NoLogo', '-NoProfile', '-ExecutionPolicy', 'Bypass',
        '-File', join(root, 'scripts/pack-plugin.ps1'),
        '-BuildDir', src, '-Arch', 'x64', '-OutputDir', dist
      ], { stdio: 'pipe' }));
    }
  } finally {
    rmSync(work, { recursive: true, force: true });
  }
});
