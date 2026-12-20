# Third-party notices

**English** | [Türkçe](docs/tr/THIRD-PARTY-NOTICES.md)

Passman is licensed under the [MIT License](LICENSE). It includes the following material from other authors, which is **not** covered by the MIT License and keeps its own license.

## EFF large word list

- **Used for:** generating passphrases (`src/Passman.Core/Passwords/Resources/eff_large_wordlist.txt`, embedded in `Passman.Core`).
- **Author:** Electronic Frontier Foundation (EFF)
- **Source:** <https://www.eff.org/dice> (file <https://www.eff.org/files/2016/07/18/eff_large_wordlist.txt>)
- **License:** Creative Commons Attribution (CC BY), under [EFF's copyright policy](https://www.eff.org/copyright) for original material on its website. The word list itself carries no license notice. The policy text names [CC BY 4.0 International](https://creativecommons.org/licenses/by/4.0/), while its badge links to [CC BY 3.0 US](https://creativecommons.org/licenses/by/3.0/us/); both require only attribution, which this notice provides.
- **Changes:** none. The file is included exactly as published (SHA-256 `addd35536511597a02fa0a9ff1e5284677b8883b83e986e43f15a3db996b903e`, checked by a test).

## zxcvbn common password list

- **Used for:** the password strength estimator (`src/Passman.Core/Passwords/Resources/zxcvbn_passwords_top10000.txt`, embedded in `Passman.Core`).
- **Author:** Dan Wheeler and Dropbox, Inc. ([zxcvbn](https://github.com/dropbox/zxcvbn))
- **Source:** `data/passwords.txt` at commit [`67c4ece`](https://github.com/dropbox/zxcvbn/blob/67c4ece9efc40c9d0a1d7d995b2b22a91be500c2/data/passwords.txt) (SHA-256 of the full file `6313cc5ef683a0461416318ee3b16f3d771a3cd10ea2aae54571d27ff95d951f`)
- **License:** MIT (below)
- **Changes:** only the first 10,000 of 47,023 lines are included, byte for byte (SHA-256 `2755a467647897a3e11c116f02e2f4cf1867a8e537991a9a4c3ccea5cde5dc3d`, checked by a test).
- **Origin of the data:** zxcvbn credits Mark Burnett's password corpus, released in 2015. The terms of that original release could not be verified.

```text
Copyright (c) 2012-2016 Dan Wheeler and Dropbox, Inc.

Permission is hereby granted, free of charge, to any person obtaining
a copy of this software and associated documentation files (the
"Software"), to deal in the Software without restriction, including
without limitation the rights to use, copy, modify, merge, publish,
distribute, sublicense, and/or sell copies of the Software, and to
permit persons to whom the Software is furnished to do so, subject to
the following conditions:

The above copyright notice and this permission notice shall be
included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

## Components in the release packages

The release packages also contain the following components, unchanged. The full license texts, including the notices of the material these components contain themselves, are in the `licenses` folder of each release package (on macOS: `Passman.app/Contents/Resources/licenses`).

| Component | Used for | License | License texts |
|---|---|---|---|
| `Microsoft.NETCore.App` | the .NET runtime, included so that users do not have to install it | MIT | `licenses/Microsoft.NETCore.App/` |
| `Avalonia` | the user interface; the packages `Avalonia.*` without a row of their own belong to it | MIT | `licenses/Avalonia/` |
| `Avalonia.Angle.Windows.Natives` | ANGLE, draws through Direct3D; Windows package only | BSD-3-Clause | `licenses/Avalonia.Angle.Windows.Natives/` |
| `SkiaSharp` | 2D drawing, with the native Skia library | MIT | `licenses/SkiaSharp*/` |
| `HarfBuzzSharp` | text shaping, with the native HarfBuzz library | MIT | `licenses/HarfBuzzSharp*/` |
| `CommunityToolkit.Mvvm` | view model helpers | MIT | `licenses/CommunityToolkit.Mvvm/` |
| `MicroCom.Runtime` | calls to native user interface APIs | MIT | `licenses/MicroCom.Runtime/` |
| `Tmds.DBus.Protocol` | D-Bus on Linux (screen readers, desktop integration) | MIT | `licenses/Tmds.DBus.Protocol/` |
| `Konscious.Security.Cryptography` | Argon2id and the BLAKE2b it needs | MIT | `licenses/Konscious.Security.Cryptography/` |

Most of these texts come straight from the NuGet packages when a release package is built, so they always match the shipped version. Four components do not include a license text in their package. Their texts are kept in [`licenses/`](licenses), copied unchanged from the commit named in the package:

| Component | Source |
|---|---|
| Avalonia 12.2.2 | [`544998e`](https://github.com/AvaloniaUI/Avalonia/tree/544998eebf83ef4682b3201b40118a5554f9a69d) (`licence.md`, `NOTICE.md`); the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0.txt), which `NOTICE.md` only refers to, was added |
| MicroCom.Runtime 0.11.7 | [`cd2fa3c`](https://github.com/kekekeks/MicroCom/tree/cd2fa3c89525fbe7b46bd13f9ec8c77bd829e815) |
| Tmds.DBus.Protocol 0.94.1 | [`b4a7fed`](https://github.com/tmds/Tmds.DBus/tree/b4a7fed0b878f74cb54f7cca84d2889af4e596ba) |
| Konscious.Security.Cryptography.Argon2 1.3.1 | [`4ed95a5`](https://github.com/kmaragon/Konscious.Security.Cryptography/tree/4ed95a5377e411506ca6868409b5c7d7ecaa859b) |

Packages used only for building and testing Passman are listed in `Directory.Packages.props`; they are not part of a release package.
