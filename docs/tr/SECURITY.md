# Güvenlik politikası

[English](../../SECURITY.md) | **Türkçe**

Passman bir parola yöneticisidir; güvenlik açıkları kullanıcıların tüm parolalarını tehlikeye atabilir. Bu yüzden açıkları **herkese açık issue olarak bildirmeyin.**

## Açık nasıl bildirilir?

1. [Gizli güvenlik bildirimi](https://github.com/drokian/passman/security/advisories/new) sayfasından bir rapor açın.
2. Açığı, etkisini ve tekrar oluşturma adımlarını yazın.
3. Gerçek parolalarınızı veya kasa dosyanızı paylaşmayın; test için yeni bir kasa oluşturun.

Bildirimleri en kısa sürede yanıtlamaya çalışırız. Düzeltme yayınlandıktan sonra, isterseniz katkınız sürüm notlarında belirtilir.

## Desteklenen sürümler

Proje 1.0 öncesindedir. Yalnızca en son yayınlanan sürüm güvenlik düzeltmesi alır.

## Kapsam

Özellikle şunlarla ilgilenilir:

- Kasa dosyasının ana parola olmadan çözülebilmesi veya değiştirilebilmesi
- Anahtar türetme ve şifreleme uygulamasındaki hatalar
- Parolaların bellekte, panoda, loglarda veya geçici dosyalarda gereğinden uzun kalması
- Uygulamanın herhangi bir şekilde ağ bağlantısı kurması
- Bağımlılıklardaki bilinen açıklar
