import { lstatSync, readFileSync, readdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

export const root = fileURLToPath(new URL('../', import.meta.url));
export const json = file => JSON.parse(readFileSync(file, 'utf8').replace(/^\uFEFF/, ''));
export const schema = json(root + 'schema/entry.schema.json');
export const categories = [
  { id: 'audio-dsp', emoji: '🎛️', 'zh-CN': '音频与 DSP', 'en-US': 'Audio & DSP' },
  { id: 'routing-automation', emoji: '🤖', 'zh-CN': '路由与自动化', 'en-US': 'Routing & Automation' },
  { id: 'ui-monitoring', emoji: '📊', 'zh-CN': '界面与监控', 'en-US': 'UI & Monitoring' },
  { id: 'streaming-gaming', emoji: '🎮', 'zh-CN': '直播与游戏', 'en-US': 'Streaming & Gaming' },
  { id: 'integration', emoji: '🔗', 'zh-CN': '外部联动', 'en-US': 'Integrations' },
  { id: 'utilities', emoji: '🛠️', 'zh-CN': '实用工具', 'en-US': 'Utilities' }
];
export const latest = entry => entry.releases.filter(r => r.version === entry.releases[0].version);

export function check(ok, message) {
  if (!ok) throw new Error(message);
}

// Only the field rules used in entry.schema.json. Cross-field rules live below.
export function field(value, rule, at) {
  if (rule.$ref) rule = schema.$defs[rule.$ref.split('/').at(-1)];
  if (rule.enum) check(rule.enum.includes(value), `${at}: expected ${rule.enum.join(', ')}`);
  if (!rule.type) return;
  const type = Array.isArray(value) ? 'array' : typeof value;
  check(value !== null && type === rule.type, `${at}: expected ${rule.type}`);
  if (type === 'string') {
    check(!(value.length > rule.maxLength) && (!rule.pattern || new RegExp(rule.pattern).test(value)), `${at}: invalid string`);
    if (rule.format === 'uri') {
      const url = new URL(value);
      check(url.protocol === 'https:' && !url.username && !url.password, `${at}: expected public HTTPS URL`);
    }
  } else if (type === 'array') {
    check(!(value.length < rule.minItems || value.length > rule.maxItems), `${at}: invalid length`);
    if (rule.uniqueItems) check(new Set(value).size === value.length, `${at}: duplicate item`);
    value.forEach((v, i) => field(v, rule.items, `${at}[${i}]`));
  } else if (type === 'object') {
    for (const key of rule.required ?? []) check(Object.hasOwn(value, key), `${at}: missing ${key}`);
    for (const [key, v] of Object.entries(value)) {
      const child = Object.hasOwn(rule.properties ?? {}, key) ? rule.properties[key] : rule.additionalProperties;
      check(child, `${at}: unknown field ${key}`);
      field(v, child, `${at}.${key}`);
    }
  }
}

export const nodeKinds = ['audio_sink', 'audio_source', 'automation_trigger', 'automation_action', 'automation_condition', 'audio_dsp'];
const processOnly = [...nodeKinds, 'driver_installer', 'plugins.connect', 'audio.background', 'ui.shell'];

export function checkRuntime({ runtime, entryKind, permissions: p }) {
  const dsp = runtime === 'native_dsp' || runtime === 'hybrid';
  const kind = entryKind === 'declarative' ? 'declarative' : entryKind === 'dll' ? 'native_dsp'
    : entryKind.endsWith('+dll') ? 'hybrid' : 'process';
  check(kind === runtime, `${entryKind} is incompatible with ${runtime}`);
  check(dsp === p.includes('audio_dsp'), `audio_dsp permission must match ${runtime}`);
  if (runtime === 'native_dsp') check(p.every(k => ['audio_dsp', 'audio.capture'].includes(k)), 'Unexpected DSP permission');
  if (runtime === 'declarative') check(!p.some(k => processOnly.includes(k)), 'Unexpected declarative permission');
  check(!p.includes('driver_installer') || p.includes('audio_sink'), 'driver_installer requires audio_sink');
  check(!p.includes('control') || !p.some(k => k.startsWith('control.')), 'Conflicting control permissions');
}

export function validateEntry(entry, id) {
  field(entry, schema, `plugins/${id}/entry.json`);
  check(id === entry.id, `Directory ${id} does not match id ${entry.id}`);
  checkRuntime(entry);
  if (entry.sourceDir) {
    check(entry.official && entry.sourceDir === `official/${id}`, `${id}: invalid sourceDir`);
    check(lstatSync(root + entry.sourceDir).isDirectory(), `${id}: sourceDir must be a directory`);
  }
  const seen = new Set();
  for (const { version, arch, url } of entry.releases) {
    const key = `${version}/${arch}`;
    check(!seen.has(key), `${id}: duplicate release ${key}`);
    seen.add(key);
    check(new URL(url).pathname.toLowerCase().endsWith('.srplugin'), `${id}: expected .srplugin URL`);
  }
}

export function entries() {
  check(schema.properties.category.enum.join() === categories.map(c => c.id).join(), 'Category enum does not match catalog categories');
  return readdirSync(root + 'plugins').filter(id => id !== '.gitkeep').sort().map(id => {
    const dir = root + 'plugins/' + id;
    check(lstatSync(dir).isDirectory() && readdirSync(dir).join() === 'entry.json', `Expected only plugins/${id}/entry.json`);
    const entry = json(dir + '/entry.json');
    validateEntry(entry, id);
    return entry;
  });
}

export function featuredEntries(list) {
  const raw = json(root + 'featured.json');
  check(Array.isArray(raw), 'featured.json: expected array');
  const byId = new Map(list.map(entry => [entry.id, entry]));
  const seen = new Set();
  const reasonRule = { type: 'object', additionalProperties: { $ref: '#/$defs/text' } };
  return raw.map((item, i) => {
    const at = `featured.json[${i}]`;
    check(item !== null && typeof item === 'object' && !Array.isArray(item), `${at}: expected object`);
    for (const key of Object.keys(item)) check(key === 'id' || key === 'reason', `${at}: unknown field ${key}`);
    check(Object.hasOwn(item, 'id'), `${at}: missing id`);
    field(item.id, schema.properties.id, `${at}.id`);
    check(!seen.has(item.id), `${at}: duplicate featured id ${item.id}`);
    check(byId.has(item.id), `${at}: plugin ${item.id} not found in plugins/`);
    if (Object.hasOwn(item, 'reason')) field(item.reason, reasonRule, `${at}.reason`);
    seen.add(item.id);
    return { entry: byId.get(item.id), reason: item.reason };
  });
}
