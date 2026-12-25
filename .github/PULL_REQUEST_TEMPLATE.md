## 变更 · Changes

<!-- 插件 ID、版本、发布链接和改动摘要。Include ID, version, release URL and a summary. -->

## 核对清单 · Checklist

- [ ] 社区登记使用 `official: false`，未修改 `featured.json` 或在 `entry.json` 中自荐。Community entries keep `official: false` and do not modify `featured.json` or self-nominate in `entry.json`.
- [ ] 已说明权限、运行时、依赖、适用版型（Full / Lite）、架构与实测范围，且 `minHostVersion` ≥ `2.20`。Document permissions, runtime, dependencies, editions, architecture and actual tests (`minHostVersion` ≥ `2.20`).
- [ ] 新包已通过 `node scripts/verify-plugin.mjs` 预检，可公开下载且 SHA-256 与根清单（无 BOM UTF-8、无未知字段）一致。Package passes `verify-plugin.mjs`, downloads publicly, and matches SHA-256 and root `plugin.json`.
- [ ] 仅提交源码、登记信息或文档，未提交打包和编译产物。No binaries or archives committed to Git.
- [ ] 已运行 `node --test scripts/tests.mjs`、`node scripts/validate.mjs --online` 和 `node scripts/render-readme.mjs --check`。
