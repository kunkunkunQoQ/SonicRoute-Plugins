import { createHash } from 'node:crypto';
import { lstatSync, readFileSync, readdirSync } from 'node:fs';
import { extname, join, resolve } from 'node:path';
import { inflateRawSync } from 'node:zlib';
import {
  check, checkRuntime, field, hasUnsafeChars, isIdentifier, isLabel, isSafeSegment,
  isText, nodeKinds, parseVersion, schema
} from './catalog.mjs';

export const limit = 1024 ** 3;
export const sha256 = data => createHash('sha256').update(data).digest('hex');
const manifestLimit = 1024 ** 2;

const MANIFEST_KEYS = new Set([
  'api', 'id', 'name', 'version', 'runtime', 'entry', 'permissions', 'nodes',
  'settingsSchema', 'installer', 'names', 'driver', 'dspEntry', 'ui', 'interpreter',
  'description', 'descriptions', 'author', 'homepage', 'minHostVersion', 'editions', 'arch'
]);
const NODE_KEYS = new Set([
  'id', 'kind', 'name', 'parameter', 'names', 'parameters', 'preFader', 'public', 'automation', 'internal'
]);
const FIELD_KEYS = new Set([
  'key', 'name', 'choices', 'default', 'type', 'min', 'max', 'maxLength', 'names', 'scale', 'unit', 'picker'
]);
const ENVELOPE_KEYS = new Set(['key', 'points', 'loop']);
const UI_KEYS = new Set(['theme', 'views', 'actions', 'hotkeys', 'events']);
const PICKERS = new Set(['app', 'device', 'capture', 'group', 'file', 'folder']);
const HOST_TABS = new Set(['apps', 'devices', 'hotkeys', 'theme', 'settings', 'automation', 'plugins', 'experimental']);
const SLOT_PERMISSIONS = {
  'main.sidebar': 'ui.page',
  'main.header.actions': 'ui.modify_existing',
  'quickpanel.header': 'ui.modify_existing',
  'quickpanel.footer': 'ui.modify_existing',
  'quickpanel.app_row.trailing': 'ui.modify_existing',
  'canvas.node.overlay': 'ui.modify_existing',
  'canvas.wire.badge': 'ui.modify_existing',
  'canvas.context_menu': 'ui.modify_existing',
  'group.context_menu': 'ui.modify_existing',
  'device.context_menu': 'ui.modify_existing',
  'device.presets': 'ui.modify_existing',
  'tray.menu': 'ui.modify_existing',
  'hotkeys.register': 'ui.modify_existing',
  'main.backdrop': 'ui.visuals',
  'main.overlay': 'ui.visuals',
  'osd.replace': 'ui.visuals'
};
const MULTI_VIEW_SLOTS = new Set([
  'main.sidebar', 'tray.menu', 'canvas.context_menu', 'group.context_menu', 'device.context_menu',
  'device.presets', 'main.header.actions', 'quickpanel.header', 'quickpanel.footer', 'quickpanel.app_row.trailing'
]);
const DECLARATIVE_TOPICS = new Set([
  'app.session', 'foreground', 'device', 'route', 'volume', 'mic.mute', 'group',
  'rule', 'theme', 'language', 'preferences', 'main', 'quickpanel', 'plugin', 'external'
]);
const IGNORED_DEV_NAMES = new Set([
  '.git', '.hg', '.svn', '.vs', '.vscode', '.idea', '__pycache__',
  '.pytest_cache', '.mypy_cache', '.ds_store', 'thumbs.db'
]);

function isPlainObject(v) {
  return v !== null && typeof v === 'object' && !Array.isArray(v);
}

function checkUnknownKeys(obj, allowed, at) {
  check(isPlainObject(obj), `${at}: expected object`);
  for (const key of Object.keys(obj)) {
    check(allowed.has(key), `${at}: unknown field "${key}" (SonicRoute strictly rejects unknown fields)`);
  }
}

function checkSafeRelativePath(path, at) {
  check(typeof path === 'string' && path.length > 0 && !path.startsWith('/') && !path.startsWith('\\') && !path.endsWith('/') && !path.endsWith('\\'), `${at}: invalid relative path`);
  const parts = path.replaceAll('\\', '/').split('/');
  check(parts.length <= 12 && parts.every(isSafeSegment), `${at}: unsafe path "${path}"`);
  return parts.join('/');
}

function parseManifestBytes(raw) {
  check(raw.length <= manifestLimit, 'plugin.json exceeds 1 MiB');
  check(!(raw.length >= 3 && raw[0] === 0xef && raw[1] === 0xbb && raw[2] === 0xbf), 'plugin.json must be UTF-8 without BOM');
  const text = new TextDecoder('utf-8', { fatal: true, ignoreBOM: true }).decode(raw);
  const manifest = JSON.parse(text);
  check(isPlainObject(manifest), 'plugin.json must be a JSON object');
  return manifest;
}

function checkLocalizedMap(map, maxLen, at) {
  check(isPlainObject(map), `${at}: expected object`);
  const entries = Object.entries(map);
  check(entries.length <= 32, `${at}: at most 32 language entries`);
  for (const [lang, value] of entries) {
    check(typeof lang === 'string' && lang.length > 0 && isText(value, maxLen), `${at}.${lang}: invalid localized text`);
  }
}

function checkPluginField(f, at) {
  checkUnknownKeys(f, FIELD_KEYS, at);
  check(isIdentifier(f.key), `${at}.key: invalid identifier`);
  check(isLabel(f.name), `${at}.name: invalid label`);
  if (f.names !== undefined && f.names !== null) checkLocalizedMap(f.names, 96, `${at}.names`);
  const type = f.type ?? 'enum';
  check(['enum', 'bool', 'int', 'string'].includes(type), `${at}.type: invalid type "${type}"`);
  if (f.picker !== undefined && f.picker !== null) {
    check(type === 'string' && PICKERS.has(f.picker), `${at}.picker: invalid picker`);
  }
  check(Object.hasOwn(f, 'default') && f.default !== undefined && f.default !== null, `${at}.default: missing`);
  let def;
  if (typeof f.default === 'string') def = f.default;
  else if (typeof f.default === 'boolean') def = f.default ? 'true' : 'false';
  else if (typeof f.default === 'number' && Number.isInteger(f.default) && f.default >= -2147483648 && f.default <= 2147483647) def = String(f.default);
  else throw new Error(`${at}.default: expected string, boolean, or 32-bit integer`);

  if (type === 'enum') {
    check(Array.isArray(f.choices) && f.choices.length >= 2 && f.choices.length <= 512, `${at}.choices: expected 2-512 items`);
    check(f.choices.every(isLabel) && new Set(f.choices).size === f.choices.length, `${at}.choices: items must be unique valid labels`);
    check(f.min === undefined && f.max === undefined && f.maxLength === undefined && f.scale === undefined && f.unit === undefined, `${at}: unexpected numeric/string constraint on enum`);
    check(f.choices.includes(def), `${at}.default: must be one of choices`);
  } else if (type === 'bool') {
    check((f.choices === undefined || (Array.isArray(f.choices) && f.choices.length === 0)) &&
      f.min === undefined && f.max === undefined && f.maxLength === undefined && f.scale === undefined && f.unit === undefined, `${at}: unexpected constraint on bool`);
    check(def === 'true' || def === 'false', `${at}.default: expected true or false`);
  } else if (type === 'int') {
    check(f.choices === undefined || (Array.isArray(f.choices) && f.choices.length === 0), `${at}.choices: not allowed on int`);
    check(f.maxLength === undefined, `${at}.maxLength: not allowed on int`);
    const min = f.min ?? 0, max = f.max ?? 100, scale = f.scale ?? 1;
    check(Number.isInteger(min) && Number.isInteger(max) && min >= -1_000_000_000 && max <= 1_000_000_000 && min < max, `${at}: invalid min/max range`);
    check(Number.isInteger(scale) && scale >= 1 && scale <= 10000, `${at}.scale: expected integer 1-10000`);
    if (f.unit !== undefined && f.unit !== null) check(typeof f.unit === 'string' && f.unit.length <= 16 && isLabel(f.unit), `${at}.unit: invalid unit`);
    check(/^-?\d+$/.test(def), `${at}.default: expected integer`);
    const n = Number(def);
    check(Number.isInteger(n) && String(n) === def && n >= min && n <= max, `${at}.default: out of range [${min}, ${max}]`);
  } else {
    check((f.choices === undefined || (Array.isArray(f.choices) && f.choices.length === 0)) &&
      f.min === undefined && f.max === undefined && f.scale === undefined && f.unit === undefined, `${at}: unexpected numeric/enum constraint on string`);
    const maxLen = f.maxLength ?? 128;
    check(Number.isInteger(maxLen) && maxLen >= 1 && maxLen <= 4096, `${at}.maxLength: expected integer 1-4096`);
    check(def.length <= maxLen && !/[\u0000-\u001f\u007f-\u009f]/.test(def), `${at}.default: invalid string default`);
  }
}

function checkEnvelope(env, at) {
  checkUnknownKeys(env, ENVELOPE_KEYS, at);
  check(isIdentifier(env.key), `${at}.key: invalid identifier`);
  if (env.loop !== undefined) check(typeof env.loop === 'boolean', `${at}.loop: expected boolean`);
  check(Array.isArray(env.points) && env.points.length >= 2 && env.points.length <= 4096, `${at}.points: expected 2-4096 points`);
  let prev = -1;
  for (let i = 0; i < env.points.length; i++) {
    const pt = env.points[i];
    check(Array.isArray(pt) && pt.length === 2 && Number.isInteger(pt[0]) && Number.isInteger(pt[1]), `${at}.points[${i}]: expected [ms, value] integers`);
    check(pt[0] >= 0 && pt[0] <= 86400000, `${at}.points[${i}]: time out of range 0-86400000`);
    if (i === 0) check(pt[0] === 0, `${at}.points[0]: first timestamp must be 0`);
    else check(pt[0] > prev, `${at}.points[${i}]: timestamps must strictly increase`);
    prev = pt[0];
  }
}

function validNavTarget(value, pages) {
  if (typeof value !== 'string' || value.length === 0) return false;
  if (pages.has(value)) return true;
  if (value.startsWith('host:')) return HOST_TABS.has(value.slice(5));
  if (value.startsWith('plugin:')) {
    const rest = value.slice(7);
    const slash = rest.indexOf('/');
    return slash > 0 && rest.indexOf('/', slash + 1) < 0 &&
      isIdentifier(rest.slice(0, slash)) && isIdentifier(rest.slice(slash + 1));
  }
  return false;
}

function checkDeclarativeUi(ui, permissions) {
  checkUnknownKeys(ui, UI_KEYS, 'ui');
  const perms = new Set(permissions);
  const grants = new Set(perms.has('control') ? [...permissions.filter(p => p !== 'control'), 'control.read', 'control.write'] : permissions);
  const views = ui.views ?? [];
  const hotkeys = ui.hotkeys ?? [];
  const actions = ui.actions ?? {};
  const events = ui.events ?? {};
  check(Array.isArray(views) && views.length <= 64, 'ui.views: expected array of at most 64 views');
  check(Array.isArray(hotkeys) && hotkeys.length <= 128, 'ui.hotkeys: expected array of at most 128 hotkeys');
  check(isPlainObject(actions) && Object.keys(actions).length <= 1024, 'ui.actions: expected object of at most 1024 actions');
  check(isPlainObject(events) && Object.keys(events).length <= 32, 'ui.events: expected object of at most 32 events');
  check(ui.theme !== undefined || views.length > 0 || hotkeys.length > 0 || Object.keys(events).length > 0,
    'ui must provide at least one of theme, views, hotkeys, or events');

  if (ui.theme !== undefined && ui.theme !== null) {
    check(perms.has('ui.visuals') && isPlainObject(ui.theme), 'ui.theme requires ui.visuals permission and an object');
  }

  const viewIds = new Set(), singleSlots = new Set(), pages = new Set();
  for (let i = 0; i < views.length; i++) {
    const v = views[i];
    check(isPlainObject(v), `ui.views[${i}]: expected object`);
    check(isIdentifier(v.id) && !viewIds.has(v.id), `ui.views[${i}].id: invalid or duplicate view id`);
    viewIds.add(v.id);
    const reqPerm = SLOT_PERMISSIONS[v.slot];
    check(reqPerm && perms.has(reqPerm), `ui.views[${i}].slot: "${v.slot}" is invalid or missing permission "${reqPerm ?? 'unknown'}"`);
    if (v.slot === 'main.sidebar') pages.add(v.id);
    else if (!MULTI_VIEW_SLOTS.has(v.slot)) {
      check(!singleSlots.has(v.slot), `ui.views[${i}].slot: duplicate single-instance slot "${v.slot}"`);
      singleSlots.add(v.slot);
    }
  }

  for (const [key, action] of Object.entries(actions)) {
    check(isIdentifier(key) && isPlainObject(action), `ui.actions.${key}: invalid action`);
    const t = action.type;
    if (t === 'osd.show') {
      check(perms.has('osd.show') && isLabel(action.text), `ui.actions.${key}: osd.show requires osd.show permission and valid text`);
    } else if (t === 'openPage') {
      check(validNavTarget(action.value, pages), `ui.actions.${key}: invalid openPage target "${action.value}"`);
    } else if (t === 'run-rule') {
      check(grants.has('control.write') && isLabel(action.value), `ui.actions.${key}: run-rule requires control.write and valid rule name/id`);
    } else if (t === 'setState') {
      check(isIdentifier(action.node) && typeof action.value === 'string' && action.value.length <= 4096 &&
        (action.id === undefined || viewIds.has(action.id)), `ui.actions.${key}: invalid setState`);
    } else if (t === 'control') {
      check((grants.has('control.read') || grants.has('control.write')) && typeof action.verb === 'string' && action.verb.length > 0 &&
        Array.isArray(action.args) && action.args.every(a => typeof a === 'string'), `ui.actions.${key}: invalid control action`);
      if (action.format !== undefined && action.format !== null) check(action.format === 'text' || action.format === 'json', `ui.actions.${key}: invalid format`);
      if (action.node !== undefined && action.node !== null) check(isIdentifier(action.node), `ui.actions.${key}: invalid target state node`);
      if (action.id !== undefined && action.id !== null) check(viewIds.has(action.id), `ui.actions.${key}: unknown view id`);
    } else if (t === 'sequence') {
      check(Array.isArray(action.args) && action.args.length >= 1 && action.args.length <= 16 &&
        action.args.every(step => typeof step === 'string' && Object.hasOwn(actions, step)), `ui.actions.${key}: invalid sequence steps`);
    } else {
      throw new Error(`ui.actions.${key}: unsupported action type "${t}"`);
    }
  }

  function checkSeq(key, stack, depth) {
    check(depth <= 4 && !stack.has(key), `ui.actions.${key}: sequence exceeds depth 4 or contains a cycle`);
    stack.add(key);
    for (const step of actions[key].args) {
      if (actions[step].type === 'sequence') checkSeq(step, stack, depth + 1);
    }
    stack.delete(key);
  }
  for (const [key, action] of Object.entries(actions)) {
    if (action.type === 'sequence') checkSeq(key, new Set(), 0);
  }

  if (Object.keys(events).length > 0) {
    check(perms.has('events.subscribe'), 'ui.events requires events.subscribe permission');
    for (const [topic, actionKey] of Object.entries(events)) {
      check(DECLARATIVE_TOPICS.has(topic) && Object.hasOwn(actions, actionKey), `ui.events.${topic}: invalid topic or missing action "${actionKey}"`);
    }
  }

  const hkIds = new Set();
  for (let i = 0; i < hotkeys.length; i++) {
    const hk = hotkeys[i];
    check(perms.has('ui.modify_existing') && isPlainObject(hk), `ui.hotkeys[${i}]: requires ui.modify_existing`);
    check(isIdentifier(hk.id) && !hkIds.has(hk.id), `ui.hotkeys[${i}].id: invalid or duplicate hotkey id`);
    hkIds.add(hk.id);
    check(Number.isInteger(hk.vk) && hk.vk >= 8 && hk.vk <= 254, `ui.hotkeys[${i}].vk: expected integer 8-254`);
    check(Number.isInteger(hk.modifiers) && hk.modifiers >= 1 && hk.modifiers <= 15, `ui.hotkeys[${i}].modifiers: expected integer 1-15`);
    if (hk.page) check(pages.has(hk.page), `ui.hotkeys[${i}].page: unknown sidebar page "${hk.page}"`);
    else check(Object.hasOwn(actions, hk.id), `ui.hotkeys[${i}]: missing matching action "${hk.id}"`);
  }
}

export function checkManifest(m, files, { allowMissingBinaries = false } = {}) {
  checkUnknownKeys(m, MANIFEST_KEYS, 'plugin.json');
  check(m.api === 1, 'plugin.json: api must be 1');
  const { runtime, entry, dspEntry, driver, installer, permissions } = m;
  const declarative = runtime === 'declarative';
  const fields = schema.properties;

  check(isIdentifier(m.id), 'plugin.json: invalid id');
  check(isLabel(m.name), 'plugin.json: invalid name');
  check(isLabel(m.version), 'plugin.json: invalid version');
  field(runtime, fields.runtime, 'plugin.json.runtime');
  field(permissions, fields.permissions, 'plugin.json.permissions');

  if (m.names !== undefined && m.names !== null) checkLocalizedMap(m.names, 96, 'plugin.json.names');
  if (m.description !== undefined && m.description !== null) check(isText(m.description, 512), 'plugin.json.description: invalid description');
  if (m.descriptions !== undefined && m.descriptions !== null) checkLocalizedMap(m.descriptions, 512, 'plugin.json.descriptions');
  if (m.author !== undefined && m.author !== null) check(isLabel(m.author), 'plugin.json.author: invalid author');
  if (m.homepage !== undefined && m.homepage !== null) {
    check(typeof m.homepage === 'string' && m.homepage.length <= 512 && !m.homepage.includes('\\') && !hasUnsafeChars(m.homepage), 'plugin.json.homepage: invalid URL');
    const url = new URL(m.homepage);
    check(url.protocol === 'https:' && !url.username && !url.password && url.hostname.length > 0, 'plugin.json.homepage: expected HTTPS URL');
  }
  if (m.minHostVersion !== undefined && m.minHostVersion !== null) {
    check(parseVersion(m.minHostVersion) !== null, 'plugin.json.minHostVersion: invalid version');
  }
  if (m.editions !== undefined && m.editions !== null) field(m.editions, fields.editions, 'plugin.json.editions');
  if (m.arch !== undefined && m.arch !== null) check(['any', 'x64', 'arm64'].includes(m.arch), 'plugin.json.arch: expected any, x64, or arm64');

  check(declarative || typeof entry === 'string', 'Missing plugin.json entry');
  const kind = declarative ? 'declarative' : extname(entry).slice(1).toLowerCase();
  const entryKind = runtime === 'hybrid' ? kind + '+dll' : kind;
  field(entryKind, fields.entryKind, 'entryKind');
  checkRuntime({ runtime, entryKind, permissions });

  if (declarative) {
    check((entry === undefined || entry === null || entry === '') && m.ui !== undefined && m.ui !== null, 'Declarative plugin must omit entry and provide ui');
    checkDeclarativeUi(m.ui, permissions);
  } else {
    check((m.ui === undefined || m.ui === null) && typeof entry === 'string' && entry.length > 0, 'Non-declarative plugin must omit ui and provide entry');
  }

  if (runtime === 'hybrid') check(typeof dspEntry === 'string' && /\.dll$/i.test(dspEntry), 'Hybrid plugin requires .dll dspEntry');
  else check(dspEntry === undefined || dspEntry === null, 'dspEntry is only allowed for hybrid runtime');

  if (m.interpreter !== undefined && m.interpreter !== null) {
    check(!declarative && runtime !== 'native_dsp' && kind === 'ps1' && ['pwsh', 'powershell'].includes(m.interpreter), 'Invalid interpreter for entry');
  }

  const hasDriver = driver !== undefined && driver !== null;
  const hasInstaller = installer !== undefined && installer !== null;
  check(!(hasDriver && hasInstaller), 'Specify either driver or installer, not both');
  const driverPath = hasDriver ? driver : hasInstaller ? installer : null;
  check(Boolean(driverPath) === permissions.includes('driver_installer'), 'driver/installer must match driver_installer permission');
  if (driverPath !== null) {
    check(typeof driverPath === 'string' && /\.exe$/i.test(driverPath) && driverPath.toLowerCase() !== entry.toLowerCase(),
      'Expected a separate installer EXE');
  }

  for (const [label, file] of [['entry', entry], ['dspEntry', dspEntry], ['driver', driverPath]]) {
    if (!file) continue;
    const norm = checkSafeRelativePath(file, `plugin.json.${label}`);
    const isBinary = /\.(exe|dll)$/i.test(norm);
    if (!(allowMissingBinaries && isBinary)) {
      check(files.has(norm.toLowerCase()), `Missing file: ${file}`);
    }
  }

  const nodes = m.nodes ?? (declarative ? [] : null);
  check(Array.isArray(nodes) && nodes.length <= 256, 'plugin.json.nodes: expected array (max 256)');
  const nodeIds = new Set();
  for (let i = 0; i < nodes.length; i++) {
    const node = nodes[i];
    const at = `plugin.json.nodes[${i}]`;
    checkUnknownKeys(node, NODE_KEYS, at);
    check(isIdentifier(node.id) && !nodeIds.has(node.id), `${at}.id: invalid or duplicate node id`);
    nodeIds.add(node.id);
    check(isLabel(node.name), `${at}.name: invalid label`);
    if (node.names !== undefined && node.names !== null) checkLocalizedMap(node.names, 96, `${at}.names`);
    check(nodeKinds.includes(node.kind), `${at}.kind: unknown node kind "${node.kind}"`);
    if (node.preFader !== undefined) check(typeof node.preFader === 'boolean' && (!node.preFader || node.kind === 'audio_sink'), `${at}.preFader requires audio_sink`);
    if (node.internal !== undefined) check(typeof node.internal === 'boolean' && (!node.internal || node.kind === 'audio_sink'), `${at}.internal requires audio_sink`);
    if (node.public !== undefined) {
      check(typeof node.public === 'boolean' && (!node.public || (node.kind === 'automation_action' && permissions.includes('plugins.connect'))),
        `${at}.public requires automation_action and plugins.connect`);
    }
    if (node.automation !== undefined && node.automation !== null) {
      check(node.kind === 'audio_dsp' && Array.isArray(node.automation) && node.automation.length <= 256, `${at}.automation requires audio_dsp (max 256)`);
      node.automation.forEach((env, j) => checkEnvelope(env, `${at}.automation[${j}]`));
    }
    const hasParam = node.parameter !== undefined && node.parameter !== null;
    const hasParams = node.parameters !== undefined && node.parameters !== null;
    if (hasParam || hasParams) {
      check(['automation_action', 'automation_trigger'].includes(node.kind), `${at}: parameter(s) only allowed on automation_action or automation_trigger`);
      if (hasParams) {
        check(node.kind === 'automation_action' && !hasParam && Array.isArray(node.parameters) && node.parameters.length >= 1 && node.parameters.length <= 128,
          `${at}.parameters: 1-128 fields on automation_action only (cannot combine with parameter)`);
        const pKeys = new Set();
        node.parameters.forEach((pf, j) => {
          checkPluginField(pf, `${at}.parameters[${j}]`);
          check(!pKeys.has(pf.key), `${at}.parameters[${j}]: duplicate key "${pf.key}"`);
          pKeys.add(pf.key);
        });
      } else {
        checkPluginField(node.parameter, `${at}.parameter`);
      }
    }
  }
  check(nodeKinds.every(k => permissions.includes(k) === nodes.some(n => n.kind === k)) &&
    nodes.filter(n => n.kind === 'audio_dsp').length <= 1, 'Nodes and permissions disagree');

  if (m.settingsSchema !== undefined && m.settingsSchema !== null) {
    check(Array.isArray(m.settingsSchema) && m.settingsSchema.length <= 256, 'plugin.json.settingsSchema: expected array (max 256)');
    const sKeys = new Set();
    m.settingsSchema.forEach((sf, i) => {
      checkPluginField(sf, `plugin.json.settingsSchema[${i}]`);
      check(!sKeys.has(sf.key), `plugin.json.settingsSchema[${i}]: duplicate key "${sf.key}"`);
      sKeys.add(sf.key);
    });
  }

  return { ...m, entryKind };
}

// Standard ZIP central directory. Only inflate the root manifest, never extract files.
export function readPackage(zip) {
  check(zip.length <= limit, 'Package exceeds 1 GiB');
  check(zip.length >= 22, 'Invalid ZIP archive');
  const u16 = i => zip.readUInt16LE(i);
  const u32 = i => zip.readUInt32LE(i);
  let end = zip.length - 22;
  const minEnd = Math.max(0, zip.length - 65557);
  while (end >= minEnd &&
    (u32(end) !== 0x06054b50 || end + 22 + u16(end + 20) !== zip.length)) end--;
  check(end >= minEnd && u32(end + 4) === 0, 'Invalid ZIP directory');
  const count = u16(end + 10);
  const cdSize = u32(end + 12);
  let pos = u32(end + 16);
  check(count !== 0xffff && cdSize !== 0xffffffff && pos !== 0xffffffff, 'ZIP64 archives are not supported');
  check(count <= 4096 && pos + cdSize === end, 'Invalid or unsupported ZIP');

  const allPaths = new Set();
  const files = new Set();
  let manifest = null, total = 0;

  for (let i = 0; i < count; i++) {
    check(pos + 46 <= end && u32(pos) === 0x02014b50, 'Invalid ZIP entry');
    const flags = u16(pos + 8);
    const method = u16(pos + 10);
    const packed = u32(pos + 20);
    const size = u32(pos + 24);
    const nameLen = u16(pos + 28);
    const extraLen = u16(pos + 30);
    const commentLen = u16(pos + 32);
    const extAttr = u32(pos + 38);
    const offset = u32(pos + 42);
    const nameEnd = pos + 46 + nameLen;
    check(nameEnd + extraLen + commentLen <= end, 'Truncated ZIP central directory entry');
    check((flags & 1) === 0, 'Encrypted ZIP entries are not supported');
    check(size !== 0xffffffff && packed !== 0xffffffff && offset !== 0xffffffff, 'ZIP64 entries are not supported');
    check((extAttr & 0x400) === 0 && [0, 0x4000, 0x8000].includes((extAttr >>> 16) & 0xf000), 'Symlinks and special ZIP entries are not allowed');

    const rawName = zip.toString('utf8', pos + 46, nameEnd);
    const name = rawName.replaceAll('\\', '/');
    pos = nameEnd + extraLen + commentLen;
    total += size;
    const isDir = name.endsWith('/');
    const trimmed = isDir ? name.slice(0, -1) : name;
    const parts = trimmed.split('/');
    check(total <= limit && trimmed.length > 0 && parts.length <= 12 && parts.every(isSafeSegment), `Invalid ZIP size or path: ${name}`);

    const lower = trimmed.toLowerCase();
    check(!allPaths.has(lower), `Duplicate or colliding ZIP path: ${name}`);
    allPaths.add(lower);
    if (isDir) continue;
    files.add(lower);

    if (name !== 'plugin.json') continue;
    check(size <= manifestLimit && (method === 0 || method === 8) && offset + 30 <= end && u32(offset) === 0x04034b50, 'Invalid plugin.json');
    check((u16(offset + 6) & 1) === 0, 'Encrypted plugin.json is not supported');
    const localNameLen = u16(offset + 26);
    const localExtraLen = u16(offset + 28);
    const start = offset + 30 + localNameLen;
    const data = start + localExtraLen;
    check(zip.toString('utf8', offset + 30, start) === name && data + packed <= end, 'Invalid manifest offset');
    const bytes = zip.subarray(data, data + packed);
    const raw = method === 0 ? bytes : inflateRawSync(bytes, { maxOutputLength: manifestLimit });
    check(raw.length === size, 'Invalid plugin.json size');
    manifest = parseManifestBytes(raw);
  }
  check(pos === end && manifest !== null, 'Expected root plugin.json');
  const result = checkManifest(manifest, files);
  return Object.defineProperty(result, '_stats', {
    value: { fileCount: files.size, totalBytes: total, archiveBytes: zip.length },
    enumerable: false
  });
}

function isIgnoredDevEntry(name) {
  const lower = name.toLowerCase();
  return IGNORED_DEV_NAMES.has(lower) || lower.endsWith('.tmp') || lower.endsWith('.swp') || lower.endsWith('.crdownload');
}

export function checkDirectory(dirPath, { allowMissingBinaries = false } = {}) {
  const rootDir = resolve(dirPath);
  const rootStat = lstatSync(rootDir);
  check(rootStat.isDirectory() && !rootStat.isSymbolicLink(), `Expected real directory: ${dirPath}`);
  const allPaths = new Set();
  const files = new Set();
  let total = 0;

  function walk(absDir, relPrefix, depth) {
    check(depth <= 12, 'Directory nesting exceeds 12 levels');
    for (const name of readdirSync(absDir)) {
      if (isIgnoredDevEntry(name)) continue;
      check(isSafeSegment(name), `Unsafe filename: ${relPrefix}${name}`);
      const abs = join(absDir, name);
      const st = lstatSync(abs);
      check(!st.isSymbolicLink(), `Symbolic link not allowed: ${relPrefix}${name}`);
      const rel = relPrefix + name;
      const lower = rel.toLowerCase();
      check(!allPaths.has(lower), `Case-insensitive path collision: ${rel}`);
      allPaths.add(lower);
      check(allPaths.size <= 4096, 'Package exceeds 4096 entries');
      if (st.isDirectory()) {
        walk(abs, rel + '/', depth + 1);
      } else if (st.isFile()) {
        total += st.size;
        check(total <= limit, 'Package exceeds 1 GiB');
        files.add(lower);
      } else {
        throw new Error(`Unsupported file type: ${rel}`);
      }
    }
  }

  walk(rootDir, '', 1);
  check(files.has('plugin.json'), 'Expected root plugin.json');
  const raw = readFileSync(join(rootDir, 'plugin.json'));
  const manifest = parseManifestBytes(raw);
  const result = checkManifest(manifest, files, { allowMissingBinaries });
  return Object.defineProperty(result, '_stats', {
    value: { fileCount: files.size, totalBytes: total },
    enumerable: false
  });
}
