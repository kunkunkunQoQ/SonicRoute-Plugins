# 打包与登记 · Packaging and submissions

`plugin.json` 给宿主读取，放在插件包根目录（**必须为无 BOM UTF-8，宿主严格拒绝未知字段**）。`entry.json` 给目录和 README 读取，放在本仓库的 `plugins/<id>/`。两者不能互换。开发可从[起步模板](templates/)起步，清单字段与权限以主仓 [API 1 协议](https://github.com/kunkunkunQoQ/SonicRoute/blob/master/docs/PLUGIN_PROTOCOL.md) 为准。

> [!TIP]
> 本仓库提供 [`schema/plugin.schema.json`](schema/plugin.schema.json) 供 VS Code 等编辑器补全校验。**请勿**在 `plugin.json` 内添加 `"$schema"` 字段（SonicRoute 会拒绝未知字段），请在编辑器的 `json.schemas` 配置中关联。

## 1. 本地预检与打包

只放运行所需的清单、入口、资源和依赖。需要 Node.js 20+、Git 和 Windows PowerShell 5.1 或 PowerShell 7，无需安装 npm 包。在本仓库根目录执行，`$BuildDir` 指向你的构建目录：

```powershell
$BuildDir = Read-Host '构建目录 / Build directory'

# 打包前离线预检（检查无 BOM UTF-8、严格字段、权限、节点、声明式 UI、路径安全）
node scripts/verify-plugin.mjs $BuildDir

# 打包为 .srplugin
./scripts/pack-plugin.ps1 -BuildDir $BuildDir -Arch any
```

- 纯 JSON（`declarative`）必须选 `any`，跨架构脚本可选 `any`，有原生二进制依赖按实际架构选 `x64` 或 `arm64`。`native_dsp` 与 `hybrid` 必须指定 `x64` 或 `arm64`；若 `plugin.json` 声明了 `arch`，必须与 `-Arch` 一致。
- 默认输出 `dist/<id>-v<version>-<arch>.srplugin`，可用 `-OutputDir` 更换目录。脚本会拒绝符号链接、过滤点文件/调试符号/常见源码与编译中间文件，按宿主同等规则校验并打印 SHA-256 与 Tag。若 Node.js 插件确实需要随包分发 `node_modules`，可显式加 `-IncludeNodeModules`。请勿把凭据或无关文件放进构建目录。
- 打包后可用 `node scripts/verify-plugin.mjs dist/<包名>.srplugin` 复核原包，并在目标版型（Full / Lite）实际导入、授权、启用和停用；开发中可在详情页开启「目录热重载」调试。

## 2. 可选生成登记草稿

社区作者用自己的 GitHub 仓库 HTTPS 地址。首次登记可用以下命令，按实际情况替换分类和架构；若 `plugin.json` 已填写 2.20 元数据（`description`、`descriptions`、`author`、`minHostVersion`、`editions`），工具会自动带入草稿：

```powershell
$Repo = Read-Host 'GitHub repo URL'
$Author = Read-Host 'Author'
$License = Read-Host 'License'
$Summary = Read-Host 'Summary'
./scripts/pack-plugin.ps1 -BuildDir $BuildDir -Arch any -UpdateEntry `
  -Repo $Repo -Author $Author -License $License -Summary $Summary -Category utilities
```

- **官方维护者**：将源码放到 `official/<id>/`，在打包命令加 `-Official`，新登记可省略 `-Repo`。工具使用本仓库 Releases，存在对应源码目录时自动补上 `sourceDir`。社区条目必须保持 `official: false` 且省略 `sourceDir`。
- **更新版本**：再次传 `-UpdateEntry`，可按需加 `-Notes`、`-MinHostVersion`、`-Editions Full,Lite`、`-Tags tag1,tag2`。工具保留旧版本、其他架构和手填字段，替换同版本同架构资产信息并将新版本排在最前。未指定时新条目默认 Full 和 Lite、最低版本 `2.20`（不得低于 `2.20`）。提交前请按实测结果核对。
- **手工登记**：也可按 [`entry.schema.json`](schema/entry.schema.json) 编写。每个 ID 只能有一个 `plugins/<id>/entry.json`。只用小写英文字母开头的稳定 ID。`name` 和 `summary` 作为默认文字，`names` 和 `summaries` 可按 `zh-CN` 和 `en-US` 补充翻译。`permissions` 与清单一致，`entryKind` 写入口扩展名，混合包附加 `+dll`。
- **固定分类（`category`）**：仅允许以下 6 个值：`audio-dsp`（🎛️ 音频与 DSP / Audio & DSP）、`routing-automation`（🤖 路由与自动化 / Routing & Automation）、`ui-monitoring`（📊 界面与监控 / UI & Monitoring）、`streaming-gaming`（🎮 直播与游戏 / Streaming & Gaming）、`integration`（🔗 外部联动 / Integrations）、`utilities`（🛠️ 实用工具 / Utilities）。
- **推荐插件（`featured.json`）**：由仓库维护者按 [`featured.schema.json`](schema/featured.schema.json) 手动管理，社区 PR 不得修改 `featured.json`，也不得在 `plugins/<id>/entry.json` 中自荐。
- **发布资产**：在对应仓库创建 Tag 为 `<id>-v<version>` 的 Release，上传本次生成的原包。确认每个 `url` 是可直接下载的公开 HTTPS 地址，SHA-256 为 64 位十六进制。最新版本排首位且同一版本的不同架构须连续排列，每个架构一条记录。打包工具不会代为发布。

## 3. 检查并提交 PR

```powershell
node --test scripts/tests.mjs
node scripts/validate.mjs
node scripts/render-readme.mjs
node scripts/render-readme.mjs --check
# 上传 Release 后（可用 --id <插件ID> 仅联网校验目标插件，或省略校验全量）
node scripts/validate.mjs --online
```

离线检查覆盖 Git 文件（防二进制混入）、Schema、跨字段规则、分类、权限、起步模板及官方源码清单一致性。在线检查逐一下载首个版本的所有架构包，核对 SHA-256、ZIP 安全属性及根目录 `plugin.json`（ID、版本、运行时、入口类型、权限以及可选 `arch`/`editions`/`minHostVersion`），不执行包内代码。用普通 ZIP 的存储或 Deflate 格式，勿加密或使用 ZIP64。

PR 请包含登记文件及生成的中英文列表。官方源码可放在 `official/`，不要向 Git 提交任何编译或打包产物。无需手改 README 的标记区。合入 `main` 时若 `plugins/`、`featured.json` 或渲染脚本有变化，工作流会自动同步列表，有差异才会提交。安全信任边界与漏洞报告见 [SECURITY.md](SECURITY.md)。

## English quick start

1. Start with a [template](templates/). Prepare a clean build folder with UTF-8 (no BOM) `plugin.json` at the root, required entry files, and runtime assets. Do not put `"$schema"` inside `plugin.json` (SonicRoute rejects unknown fields); associate [`schema/plugin.schema.json`](schema/plugin.schema.json) in your editor instead. Run `node scripts/verify-plugin.mjs <dir>` to pre-flight check before packing. Requires Node.js 20+, Git, and PowerShell — no npm install needed.
2. Pack with `-Arch any` for declarative/portable plugins or `x64` / `arm64` for native DLL/EXE builds. Use `-UpdateEntry` with your repository URL, author, license, summary, and category (`audio-dsp`, `routing-automation`, `ui-monitoring`, `streaming-gaming`, `integration`, or `utilities`) to create or update a draft (2.20 manifest metadata like `description`, `author`, `minHostVersion`, and `editions` is picked up automatically). Keep `official: false` for community entries, and do not modify `featured.json`.
3. Test the package in SonicRoute 2.20+. Publish that exact `.srplugin` file in your own repository under tag `<id>-v<version>`. Keep the newest version first, group assets of the same version together, and list one asset per architecture. Run the test, validation (`--online` or `--online --id <id>`), and README check commands above.
4. Submit `plugins/<id>/entry.json` and the generated README changes. Keep binaries and archives out of Git. The registry tools, schemas, and templates use [MIT](LICENSE); each plugin keeps its own license. See [SECURITY.md](SECURITY.md) for the trust model and reporting process.
