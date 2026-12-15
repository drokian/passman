# Third-party notices

**English** | [Türkçe](docs/tr/THIRD-PARTY-NOTICES.md)

Passman is licensed under the [MIT License](LICENSE). It includes the following material from other authors, which is **not** covered by the MIT License and keeps its own license.

## EFF large word list

- **Used for:** generating passphrases (`src/Passman.Core/Passwords/Resources/eff_large_wordlist.txt`, embedded in `Passman.Core`).
- **Author:** Electronic Frontier Foundation (EFF)
- **Source:** <https://www.eff.org/dice> (file <https://www.eff.org/files/2016/07/18/eff_large_wordlist.txt>)
- **License:** Creative Commons Attribution (CC BY), under [EFF's copyright policy](https://www.eff.org/copyright) for original material on its website. The word list itself carries no license notice. The policy text names [CC BY 4.0 International](https://creativecommons.org/licenses/by/4.0/), while its badge links to [CC BY 3.0 US](https://creativecommons.org/licenses/by/3.0/us/); both require only attribution, which this notice provides.
- **Changes:** none. The file is included exactly as published (SHA-256 `addd35536511597a02fa0a9ff1e5284677b8883b83e986e43f15a3db996b903e`, checked by a test).

## NuGet packages

Packages that Passman depends on are listed in `Directory.Packages.props`; each is distributed under its own license, shown on its NuGet page.
