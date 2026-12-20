import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { check, entries, latest, root, schema } from './catalog.mjs';

const list = entries();
const start = '<!-- PLUGINS:START -->', end = '<!-- PLUGINS:END -->';
const categories = schema.properties.category.enum;
const labels = {
  'zh-CN': ['音频处理', '录音', '界面', '主题', '自动化', '集成', '实用工具'],
  'en-US': ['DSP', 'Recording', 'UI', 'Themes', 'Automation', 'Integration', 'Utilities']
};

// Keep registry text inside its table cell, including Markdown punctuation.
const text = s => s.replace(/\s+/g, ' ').replace(/[&<>|\\[\]*_`~!]/g, c => `&#${c.charCodeAt(0)};`);
const url = s => new URL(s).href.replace(/[()|\\]/g, encode);
function encode(c) { return '%' + c.charCodeAt(0).toString(16); }

function render(lang) {
  const zh = lang === 'zh-CN';
  const local = (map, fallback) => text(map?.[lang] || map?.[lang.slice(0, 2)] || map?.['en-US'] || fallback);
  const lines = [zh ? '### 官方插件' : '### Official plugins', ''];
  function table(group, official) {
    lines.push(zh ? '| 插件与源码 | 简介 | 作者 | 兼容性 | 下载 |' : '| Plugin & source | Summary | Author | Compatibility | Download |',
      '| --- | --- | --- | --- | --- |');
    for (const e of group) {
      const name = local(e.names, e.name);
      const details = `[${name}](plugins/${e.id}/entry.json)`;
      const dir = e.sourceDir ?? 'official/' + e.id;
      const source = official && existsSync(root + dir) ? dir + '/' : url(e.repo);
      const src = `[${zh ? '源码' : 'Source'}](${source})`;
      const downloads = latest(e).map(r => `[${r.arch}](${url(r.url)})`).join(' · ');
      const host = `${e.editions.join(' / ')} ≥ ${e.minHostVersion}`;
      lines.push(`| ${details} · ${src} | ${local(e.summaries, e.summary)} | ${text(e.author)} | ${host} | v${text(e.releases[0].version)} · ${downloads} |`);
    }
    lines.push('');
  }
  const official = list.filter(e => e.official);
  if (official.length) table(official, true);
  else lines.push(zh ? '暂时没有已发布的官方插件。可以先从[起步模板](templates/)动手。'
    : 'No official plugins have been published yet. Try the [starter templates](templates/).', '');
  lines.push(zh ? '### 社区插件' : '### Community plugins', '');
  if (list.length === official.length) lines.push(zh ? '还没有社区插件。欢迎[登记你的插件](CONTRIBUTING.md)。'
    : 'No community plugins yet. [List your plugin](CONTRIBUTING.md).', '');
  categories.forEach((category, i) => {
    const group = list.filter(e => !e.official && e.category === category);
    if (!group.length) return;
    lines.push('#### ' + labels[lang][i], '');
    table(group, false);
  });
  return lines.join('\n');
}

for (const [file, lang] of [['README.md', 'zh-CN'], ['README.en.md', 'en-US']]) {
  const before = readFileSync(root + file, 'utf8');
  const from = before.indexOf(start), to = before.indexOf(end);
  check(from >= 0 && to > from && before.lastIndexOf(start) === from && before.lastIndexOf(end) === to, `${file}: invalid markers`);
  const nl = before.includes('\r\n') ? '\r\n' : '\n';
  const after = before.slice(0, from + start.length) + nl + nl + render(lang).replaceAll('\n', nl) + nl + before.slice(to);
  if (after === before) console.log(`${file} is up to date.`);
  else if (process.argv.includes('--check')) {
    console.error(`${file} is stale. Run node scripts/render-readme.mjs`);
    process.exitCode = 1;
  } else {
    writeFileSync(root + file, after);
    console.log(`Updated ${file}.`);
  }
}
