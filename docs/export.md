---
order: 2
description: Install the Unity package and publish the Speed Limiter sample on a static site.
---

# Install and export

## Install in Unity {#install}

In Unity 2022.3 or later, open **Window → Package Manager**. Choose **Add package from git URL** and paste this address.

```text
https://github.com/kibalab/UnityWebInspector.git?path=/unity/com.kibalab.web-inspector#v0.6.1
```

Without Git, download the [0.6.1 package](https://github.com/kibalab/UnityWebInspector/releases/download/v0.6.1/com.kibalab.web-inspector-0.6.1.tgz) and choose **Add package from tarball**.

## Export the sample {#export}

1. Open **Web Inspector Exporter → Samples** in Package Manager and import **Speed Limiter**.
2. Add `SpeedLimiter` to a GameObject and select it in the Hierarchy.
3. Choose **Tools → Web Inspector → Export Web Inspector (Portable)** and select an empty folder.

## Preview and publish {#publish}

With Python 3 installed, run this command in the exported folder.

```sh
python -m http.server 8000 --bind 127.0.0.1
```

Open [the local preview](http://127.0.0.1:8000/) and try [the checkbox](./index.md#example). The page loads `inspector.json` over HTTP. Opening `index.html` directly can block this request.

To show just one component, append `?component=SpeedLimiter&panel=content` to the page URL. Replace `SpeedLimiter` with your component’s type name.

Before uploading the entire folder, review `inspector.json` for serialized values, asset paths and method instructions. Unsupported API calls appear in the page’s diagnostics.
