# SonicRoute plugin directory

[简体中文](README.md) · **English** · [SonicRoute](https://github.com/kunkunkunQoQ/SonicRoute)

Find official and community plugins for SonicRoute on Windows. Use a build with a **Plugins** page. These templates target **2.20 Beta · API 1**. Full and Lite manage installations and permissions separately.

## Install in three steps

1. **Drop the package onto Plugins.** Download the `.srplugin` for your host architecture below. Drag it onto the Plugins page. During development you can also drop a folder with `plugin.json` at its root.
2. **Review permissions.** Click the plugin name to see the registry entry. Check the publisher, SHA-256, version, runtime and requested permissions. Importing the same ID replaces the installed copy.
3. **Enable the plugin.** New installs start disabled. Click **Enable** once you trust the package. Scripts need the matching interpreter. For DSP, select a target on the plugin card.

> **Safety** · A listing and a matching hash do not guarantee safe code. Processes and scripts run with your user privileges. DLLs run inside SonicRoute. Only install packages you trust. For recovery, exit the affected edition, run `SonicRoute.exe --safe-mode --main`, then disable or remove the suspect plugin.

## Build a plugin with AI

Pick one of the [six starter templates](templates/). Give your AI assistant the [AI plugin guide](https://github.com/kunkunkunQoQ/SonicRoute/blob/Beta/docs/AI_PLUGIN_GUIDE.md) and your requirements. Check permissions and interfaces against the [plugin protocol](https://github.com/kunkunkunQoQ/SonicRoute/blob/Beta/docs/PLUGIN_PROTOCOL.md). Browse the [official source directory](official/) for reference implementations.

[Packaging and submissions](CONTRIBUTING.md) · [Suggest a plugin or report an issue](https://github.com/kunkunkunQoQ/SonicRoute-Plugins/issues/new/choose)

## Plugin list

<!-- PLUGINS:START -->

### Official plugins

No official plugins have been published yet. Try the [starter templates](templates/).

### Community plugins

No community plugins yet. [List your plugin](CONTRIBUTING.md).

<!-- PLUGINS:END -->

## License

The scripts and templates in this repository use the [MIT License](LICENSE). Each plugin has its own license, listed in its entry and source repository. Download packages from the author's Releases.
