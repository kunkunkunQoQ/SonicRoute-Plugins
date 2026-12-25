import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { categories, check, entries, featuredEntries, latest, root } from './catalog.mjs';

const catMap = new Map(categories.map(c => [c.id, c]));
const start = '<!-- PLUGINS:START -->', end = '<!-- PLUGINS:END -->';

// Keep registry text inside its table cell, including Markdown punctuation.
const text = s => s.trim().replace(/\s+/g, ' ').replace(/[&<>|\\[\]*_`~!]/g, c => `&#${c.charCodeAt(0)};`);
const url = s => new URL(s).href.replace(/[()|\\]/g, encode);
function encode(c) { return '%' + c.charCodeAt(0).toString(16); }
const pickLocal = (map, lang, fallback) => map?.[lang] || map?.[lang.slice(0, 2)] || map?.['en-US'] || fallback;
const compat = e => `${e.editions.join(' / ')} ≥ ${text(e.minHostVersion)}`;
const downloadCell = e => `v${text(e.releases[0].version)} · ${latest(e).map(r => `[${r.arch}](${url(r.url)})`).join(' · ')}`;

function capabilities(e) {
  const kind = e.runtime === e.entryKind ? e.runtime : `${e.runtime}/${e.entryKind}`;
  const perms = e.permissions.slice(0, 4);
  const rest = e.permissions.length - perms.length;
  const items = [kind, ...perms].map(v => `\`${v}\``);
  if (rest > 0) items.push(`+${rest}`);
  return items.join(' ');
}

function sourceLink(e, zh) {
  const dir = e.sourceDir ?? 'official/' + e.id;
  const href = existsSync(root + dir) ? dir + '/' : url(e.repo);
  return `[${zh ? '源码' : 'Source'}](${href})`;
}

export function render(lang, list, featured) {
  const zh = lang === 'zh-CN';
  const catLabel = id => {
    const cat = catMap.get(id);
    return `[${cat.emoji} ${cat[lang]}](#cat-${cat.id})`;
  };
  const lines = [];

  lines.push('<a name="featured-plugins"></a>', '', zh ? '## 🌟 推荐插件' : '## 🌟 Featured Plugins', '');
  if (featured.length) {
    lines.push(
      zh ? '| 插件 | 分类 | 推荐理由 | 来源 | 下载 |' : "| Plugin | Category | Why it's featured | Source | Download |",
      '| --- | --- | --- | --- | --- |'
    );
    for (const { entry: e, reason } of featured) {
      const cat = catMap.get(e.category);
      const name = text(pickLocal(e.names, lang, e.name));
      const summary = pickLocal(e.summaries, lang, e.summary);
      const note = text(pickLocal(reason, lang, summary));
      const origin = e.official ? (zh ? '⭐ 官方' : '⭐ Official') : (zh ? '社区' : 'Community');
      lines.push(`| ${cat.emoji} **[${name}](plugins/${e.id}/entry.json)** | ${catLabel(e.category)} | ${note} | ${origin} | ${downloadCell(e)} |`);
    }
    lines.push('');
  } else {
    lines.push(
      zh ? '暂无推荐插件。推荐列表由仓库维护者在 [`featured.json`](featured.json) 中统一管理。'
        : 'No featured plugins yet. The featured list is curated by repository maintainers in [`featured.json`](featured.json).',
      ''
    );
  }

  const official = list.filter(e => e.official);
  lines.push('<a name="official-plugins"></a>', '', zh ? '## ⭐ 官方插件（含参考源码）' : '## ⭐ Official Plugins (Reference Source Included)', '');
  if (official.length) {
    lines.push(
      zh ? '| 插件与源码 | 简介 | 分类 | 最低版本 | 能力标签 | 下载 |' : '| Plugin & source | Summary | Category | Min version | Capabilities | Download |',
      '| --- | --- | --- | --- | --- | --- |'
    );
    for (const e of official) {
      const name = text(pickLocal(e.names, lang, e.name));
      const summary = text(pickLocal(e.summaries, lang, e.summary));
      lines.push(`| **[${name}](plugins/${e.id}/entry.json)** · ${sourceLink(e, zh)} | ${summary} | ${catLabel(e.category)} | ${compat(e)} | ${capabilities(e)} | ${downloadCell(e)} |`);
    }
    lines.push('');
  } else {
    lines.push(
      zh ? '暂无已发布的官方插件。可先查看[起步模板](templates/)与[官方源码目录](official/)。'
        : 'No official plugins have been published yet. See the [starter templates](templates/) and [official source directory](official/).',
      ''
    );
  }

  const groups = new Map(categories.map(cat => [cat.id, list.filter(e => e.category === cat.id)]));
  const nav = categories.map(cat => {
    const count = groups.get(cat.id).length;
    return count > 0
      ? `${cat.emoji} [${cat[lang]}](#cat-${cat.id}) (${count})`
      : `${cat.emoji} ${cat[lang]} (0)`;
  }).join(' · ');
  lines.push('<a name="plugin-categories"></a>', '', zh ? '## 📂 插件分类' : '## 📂 Browse by Category', '', nav, '');
  if (!list.length) {
    lines.push(
      zh ? '暂无已登记插件。欢迎参考[起步模板](templates/)与[提交指南](CONTRIBUTING.md)登记第一个插件。'
        : 'No plugins listed yet. Check the [starter templates](templates/) and [submission guide](CONTRIBUTING.md) to list the first plugin.',
      ''
    );
  } else {
    for (const cat of categories) {
      const group = groups.get(cat.id);
      if (!group.length) continue;
      lines.push(`<a name="cat-${cat.id}"></a>`, '', `### ${cat.emoji} ${cat[lang]}`, '');
      lines.push(
        zh ? '| 插件 | 简介 | 作者 | 兼容性 | 下载 |' : '| Plugin | Summary | Author | Compatibility | Download |',
        '| --- | --- | --- | --- | --- |'
      );
      for (const e of group) {
        const name = text(pickLocal(e.names, lang, e.name));
        const badge = e.official ? (zh ? ' · ⭐ 官方' : ' · ⭐ Official') : '';
        const summary = text(pickLocal(e.summaries, lang, e.summary));
        lines.push(`| **[${name}](plugins/${e.id}/entry.json)**${badge} | ${summary} | ${text(e.author)} | ${compat(e)} | ${downloadCell(e)} |`);
      }
      lines.push('');
    }
  }

  return lines.join('\n').trimEnd() + '\n';
}

const isMain = process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url);
if (isMain) {
  const list = entries();
  const featured = featuredEntries(list);
  for (const [file, lang] of [['README.md', 'zh-CN'], ['README.en.md', 'en-US']]) {
    const before = readFileSync(root + file, 'utf8');
    const from = before.indexOf(start), to = before.indexOf(end);
    check(from >= 0 && to > from && before.lastIndexOf(start) === from && before.lastIndexOf(end) === to, `${file}: invalid markers`);
    const nl = before.includes('\r\n') ? '\r\n' : '\n';
    const after = before.slice(0, from + start.length) + nl + nl + render(lang, list, featured).replaceAll('\n', nl) + nl + before.slice(to);
    if (after === before) console.log(`${file} is up to date.`);
    else if (process.argv.includes('--check')) {
      console.error(`${file} is stale. Run node scripts/render-readme.mjs`);
      process.exitCode = 1;
    } else {
      writeFileSync(root + file, after);
      console.log(`Updated ${file}.`);
    }
  }
}
