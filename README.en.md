# UnityWebInspector

[한국어](README.md) · English · [日本語](README.ja.md) · [Documentation](https://kibalab.github.io/UnityWebInspector/)

Export the Inspector for a Unity GameObject, Material, or ScriptableObject as a static web page. When you change a value in the browser, the custom editor reevaluates its conditions and applies its limits. Changes stay in the browser.

## Installation

In Unity 2022.3 or later, open Package Manager, choose **Add package from git URL**, and enter the following URL.

```text
https://github.com/kibalab/UnityWebInspector.git?path=/unity/com.kibalab.web-inspector#v0.6.1
```

To install without Git, download the [0.6.1 archive](https://github.com/kibalab/UnityWebInspector/releases/download/v0.6.1/com.kibalab.web-inspector-0.6.1.tgz) and choose **Add package from tarball**. To work on the package source, choose **Add package from disk** and select [package.json](unity/com.kibalab.web-inspector/package.json).

## Speed Limiter example

1. In Package Manager, import **Speed Limiter** from **Samples** and add the component to a GameObject.
2. Select the GameObject, choose **Tools → Web Inspector → Export Web Inspector (Portable)**, and select an empty folder.
3. [Serve the exported folder](unity/com.kibalab.web-inspector/README.md#english) and turn on **Enable Speed**. The **Speed** field appears. Enter `120` and the editor clamps the value to `100`.

## Development

[Editor/Portable](unity/com.kibalab.web-inspector/Editor/Portable) collects serialized values, editor styles, and .NET Common Intermediate Language (CIL) instructions for the relevant methods. [WebRuntime~](unity/com.kibalab.web-inspector/WebRuntime~) runs the instructions in the browser and renders GUI calls as HTML controls.

Use Node.js 22 or later. Run `npm test` to check the runtime. Run `npm run release` to run the tests and create a UPM archive in the repository root. No npm dependencies are required.

On Windows, run these commands in PowerShell 7 to install the same archive in a fresh project for each Unity version and verify exports of a custom editor, project assets, and a Standard material.

```powershell
./scripts/pack-portable.ps1 -Verify -Version 2022.3.22f1
./scripts/pack-portable.ps1 -VerifyOnly -Version 6000.1.13f1
```

With [Tora](https://github.com/kibalab/Tora) CLI 0.15.0 installed, run `npm run docs` to build the site in `build/`. Set `TORA_BIN` to use a specific executable.

[MIT license](LICENSE)
