# Üçüncü taraf bildirimleri

[English](../../THIRD-PARTY-NOTICES.md) | **Türkçe**

Passman [MIT Lisansı](../../LICENSE) ile lisanslanmıştır. Başka yazarlara ait aşağıdaki içeriği barındırır; bu içerik MIT Lisansı kapsamında **değildir** ve kendi lisansını korur.

## EFF büyük kelime listesi

- **Kullanım amacı:** parola cümlesi üretmek (`src/Passman.Core/Passwords/Resources/eff_large_wordlist.txt`, `Passman.Core` içine gömülü).
- **Yazar:** Electronic Frontier Foundation (EFF)
- **Kaynak:** <https://www.eff.org/dice> (dosya: <https://www.eff.org/files/2016/07/18/eff_large_wordlist.txt>)
- **Lisans:** EFF'in web sitesindeki özgün içerik için geçerli [telif politikası](https://www.eff.org/copyright) gereğince Creative Commons Atıf (CC BY). Kelime listesinin kendisinde lisans bildirimi yoktur. Politika metni [CC BY 4.0 Uluslararası](https://creativecommons.org/licenses/by/4.0/) der, sayfadaki rozet ise [CC BY 3.0 US](https://creativecommons.org/licenses/by/3.0/us/) sürümüne bağlantı verir; ikisi de yalnızca atıf ister ve bu bildirim o atfı sağlar.
- **Değişiklikler:** yok. Dosya yayımlandığı gibi eklendi (SHA-256 `addd35536511597a02fa0a9ff1e5284677b8883b83e986e43f15a3db996b903e`, bir test tarafından denetlenir).

## zxcvbn yaygın parola listesi

- **Kullanım amacı:** parola güç ölçer (`src/Passman.Core/Passwords/Resources/zxcvbn_passwords_top10000.txt`, `Passman.Core` içine gömülü).
- **Yazar:** Dan Wheeler ve Dropbox, Inc. ([zxcvbn](https://github.com/dropbox/zxcvbn))
- **Kaynak:** [`67c4ece`](https://github.com/dropbox/zxcvbn/blob/67c4ece9efc40c9d0a1d7d995b2b22a91be500c2/data/passwords.txt) commit'indeki `data/passwords.txt` (dosyanın tamamının SHA-256 özeti `6313cc5ef683a0461416318ee3b16f3d771a3cd10ea2aae54571d27ff95d951f`)
- **Lisans:** MIT (aşağıda, özgün İngilizce metin)
- **Değişiklikler:** 47.023 satırın yalnızca ilk 10.000'i bayt bayt alındı (SHA-256 `2755a467647897a3e11c116f02e2f4cf1867a8e537991a9a4c3ccea5cde5dc3d`, bir test tarafından denetlenir).
- **Verinin kökeni:** zxcvbn, Mark Burnett'in 2015'te yayımladığı parola derlemesini kaynak olarak anar. O özgün yayının koşulları doğrulanamadı.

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

## NuGet paketleri

Passman'ın bağımlı olduğu paketler `Directory.Packages.props` içinde listelenir; her biri NuGet sayfasında belirtilen kendi lisansıyla dağıtılır.
