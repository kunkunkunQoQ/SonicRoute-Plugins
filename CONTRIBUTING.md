# 打包与登记 · Packaging and submissions

`plugin.json` 给宿主读取，放在插件包根目录。`entry.json` 给目录和 README 读取，放在本仓库的 `plugins/<id>/`。两者不能互换。开发可从[模板](templates/)起步，清单字段与权限以主仓 [API 1 协议](https://github.com/kunkunkunQoQ/SonicRoute/blob/Beta/docs/PLUGIN_PROTOCOL.md) 为准。

## 1. 准备构建目录

只放运行所需的清单、入口、资源和依赖。需要 Node.js 20+、Git 和 Windows PowerShell 5.1 或 PowerShell 7。无需安装 npm 包。在本仓库根目录执行，以下命令中的 `$BuildDir` 指向你的实际构建目录。

```powershell
$BuildDir = Read-Host '构建目录 / Build directory'
./scripts/pack-plugin.ps1 -BuildDir $BuildDir -Arch any
```

- 纯 JSON 和跨架构脚本可以选 `any`，有原生二进制依赖则按实际架构选 `x64` 或 `arm64`。有 DLL 时必须指定架构。
- 默认输出 `dist/<id>-v<version>-<arch>.srplugin`，可用 `-OutputDir` 更换目录。脚本过滤点文件、调试文件、常见编译中间文件、缓存和旧包，检查根清单、权限、节点与入口文件，打印 SHA-256 和 Tag。请勿把凭据或无关文件放进构建目录。
- 在目标版型实际导入、授权、启用和停用。核对依赖、声明权限和退出行为。

## 2. 可选生成登记草稿

社区作者用自己的 GitHub 仓库 HTTPS 地址。首次登记可用以下命令，按实际情况替换分类和架构。

```powershell
$Repo = Read-Host 'GitHub repo URL'
$Author = Read-Host 'Author'
$License = Read-Host 'License'
$Summary = Read-Host 'Summary'
./scripts/pack-plugin.ps1 -BuildDir $BuildDir -Arch any -UpdateEntry `
  -Repo $Repo -Author $Author -License $License -Summary $Summary -Category utilities
```

- **官方维护者** 将源码放到 `official/<id>/`，在打包命令加 `-Official`，新登记可省略 `-Repo`。工具会使用本仓库的 Releases，存在对应源码目录时补上 `sourceDir`。社区条目保持 `official: false`，省略 `sourceDir`。
- **更新版本** 再次传 `-UpdateEntry`，可加 `-Notes`、`-MinHostVersion`。工具保留旧版本、其他架构和自填字段，替换同版本同架构的资产信息，把本次版本放在最前。未指定时新条目默认 Full 和 Lite、最低版本 `2.20`。提交前按实测结果修正。
- **手工登记** 也可按 [entry.schema.json](schema/entry.schema.json) 编写。每个 ID 只能有一个 `plugins/<id>/entry.json`。只用小写英文字母开头的稳定 ID。`name` 和 `summary` 作为默认文字，`names` 和 `summaries` 可按 `zh-CN` 和 `en-US` 补充翻译。`permissions` 与清单一致，`entryKind` 写入口扩展名，混合包附加 `+dll`。
- **固定分类（`category`）** 仅允许以下 6 个值：`audio-dsp`（🎛️ 音频与 DSP / Audio & DSP）、`routing-automation`（🤖 路由与自动化 / Routing & Automation）、`ui-monitoring`（📊 界面与监控 / UI & Monitoring）、`streaming-gaming`（🎮 直播与游戏 / Streaming & Gaming）、`integration`（🔗 外部联动 / Integrations）、`utilities`（🛠️ 实用工具 / Utilities）。
- **推荐插件（`featured.json`）** 由仓库维护者手动管理，社区 PR 不得修改 `featured.json`，也不得在 `plugins/<id>/entry.json` 中自荐（Schema 会拒绝未知字段）。每项格式为 `{ "id": "<plugin-id>", "reason": { "zh-CN": "...", "en-US": "..." } }`，`reason` 可选。
- **发布资产** 在对应仓库创建 Tag 为 `<id>-v<version>` 的 Release，上传本次生成的原包。确认每个 `url` 是可以直接下载的公开 HTTPS 地址，SHA-256 为 64 位十六进制。最新版本排首位，每个架构一条记录。打包工具不会代为发布。

## 3. 检查并提交 PR

```powershell
node scripts/validate.mjs
node scripts/render-readme.mjs
node scripts/render-readme.mjs --check
# 上传 Release 后 / After publishing the release
node scripts/validate.mjs --online
```

离线检查覆盖 Git 文件、规范、目录、权限和源码路径。在线检查逐一下载首个版本的所有架构包，核对 SHA-256，读取 ZIP 根目录的 `plugin.json` 比对 ID、版本、运行时、入口类型和权限，不执行包内代码。用普通 ZIP 的存储或 Deflate 格式，勿加密或使用 ZIP64。

PR 请包含登记文件及生成的中英文列表。官方源码可放在 `official/`，不要向 Git 提交任何编译或打包产物。无需手改 README 的标记区。合入 `main` 时若 `plugins/` 或 `featured.json` 有变化，工作流会自动同步列表，有差异才会提交。

## English quick start

1. Start with a [template](templates/). Prepare a clean build folder with `plugin.json` at the root, the required entry files and runtime assets. Use Node.js 20+, Git and PowerShell. Run the commands above from this checkout. No npm install is needed.
2. Pack with `-Arch any` for portable plugins or `x64` / `arm64` for native code. Use `-UpdateEntry` with your repository URL, author, license, summary and category (`audio-dsp`, `routing-automation`, `ui-monitoring`, `streaming-gaming`, `integration`, or `utilities`) to create a draft. Keep `official` false for community entries, and do not modify `featured.json` or add self-recommendation fields to `entry.json` (`featured.json` is maintainer-curated). Review the editions, minimum host version, permissions and translations against the [schema](schema/entry.schema.json).
3. Test the package in SonicRoute. Publish that exact file in your own repository under tag `<id>-v<version>`. Put the latest version first, one asset per architecture. Run the validation and rendering commands above. Online validation compares the latest packages with their registered hashes and manifests.
4. Submit `plugins/<id>/entry.json` and the generated README changes. Keep binaries and archives out of Git. The registry tools and templates use [MIT](LICENSE). Each plugin keeps its own license.
