# Mini Yazıcı

**Türkçe** | [English](README.en.md)

Bluetooth'lu 58 mm mini termal yazıcılar için Windows programı. Telefon uygulamasına gerek kalmadan bilgisayardan resim, belge, not ve QR kod basar. İstersen yazıcıya bir IP adresi verir, kasa ve sipariş programların onu normal bir fiş yazıcısı gibi görür.

<img src="docs/yazici.jpg" width="230" align="right" alt="Polosmart PSM147 mini yazıcı">

**[Kurulum dosyasını indir](https://github.com/Yunusaykt/miniyazici/releases/latest)** (Windows 10/11, 64 bit)

Program ücretsiz, arayüzü Türkçe ve İngilizce.

## Benim yazıcımda çalışır mı?

Yazıcının Bluetooth adı `MXW` ile başlıyorsa (genelde `MXW01`) büyük ihtimalle çalışır. Adı görmek için yazıcıyı aç, telefonunun Bluetooth listesine bak.

| Yazıcı | Durum |
| --- | --- |
| Polosmart PSM147 (Bluetooth adı MXW01) | Denendi, çalışıyor |
| Adı MXW01 olan diğer mini ve kedi yazıcılar | Aynı protokol, çalışması beklenir ama denenmedi |
| GB01, GB02, GB03, GT01, MX05 gibi modeller | Çalışmaz, farklı protokol kullanıyorlar. [rbaron/catprinter](https://github.com/rbaron/catprinter) işini görebilir |

Başka bir markada denediysen [buradan yaz](https://github.com/Yunusaykt/miniyazici/issues), listeye ekleyelim.

## Neler yapıyor?

![Resim sayfası](docs/tr/resim.png)

- **Resim:** Parlaklık, karşıtlık, netlik, kırpma, döndürme. Büyük resimleri 2-4 şeride bölüp poster yapabilirsin.
- **Belge:** PDF, Word, Excel ve PowerPoint. Kenar boşluklarını atar, istersen yan basıp yazıyı büyütür. Office dosyaları için bilgisayarda Office kurulu olmalı.
- **Metin:** Yapılacaklar, alışveriş listesi, kargo etiketi gibi hazır şablonlar.
- **QR ve barkod:** Bağlantı, Wi-Fi, kişi kartı, EAN-13, EAN-8, Code 128, Code 39.
- **Çizim:** Fareyle ya da kalemle çiz, bas.
- **Ctrl+P:** Windows'ta yazıcı olarak görünür. Word'den, Chrome'dan, her yerden basarsın.
- **Geçmiş:** Eski baskıları bul, tekrar bas.
- **Kağıt tasarrufu:** Uzun boşlukları kısaltır, baskı aralarında kağıdı biraz geri sarar.

| | |
| --- | --- |
| ![Metin sayfası](docs/tr/metin.png) | ![QR sayfası](docs/tr/qr.png) |
| ![Koyu tema](docs/tr/koyu-tema.png) | ![Ayarlar](docs/tr/ayarlar.png) |

## İş modu: fiş yazıcısı gibi kullanmak

![İş modu](docs/tr/is-modu.png)

Yazılımında fiş basmayı denemek istiyorsun ama elinde ağ yazıcısı yoksa bu mod tam o iş için.

1. Programda **İş modu**na geç.
2. **Boş adres bul**, sonra **Kur** de. Windows bir kez yönetici izni ister.
3. Kasa ya da sipariş programına ağ yazıcısı ekle: programın gösterdiği IP, port `9100`, kağıt 58 mm.

Gelen ESC/POS fişleri ekranda görünür. Hemen basılsın mı, sana mı sorsun, yoksa hiç kağıt harcamadan yalnızca ekranda mı kalsın, sen seçersin. 80 mm'lik fişler 58 mm'ye sığdırılır. Yazıcının durum sorgularına (kağıt var mı, açık mı) da cevap verir.

Adres varsayılan olarak yalnızca kendi bilgisayarından erişilebilir. Ağdaki başka cihazlar da bassın istersen aynı sayfadan açabilirsin.

## Kurulum

1. [Son sürümden](https://github.com/Yunusaykt/miniyazici/releases/latest) `MiniYaziciKurulum.exe` dosyasını indir ve çalıştır.
2. Dosya imzalı olmadığı için Windows "bilinmeyen yayıncı" diye uyarabilir. "Ek bilgi" ve "Yine de çalıştır" ile devam edebilirsin. İçin rahat etmezse aşağıdaki gibi kaynaktan kendin derle.
3. Kurulum yerini, kısayolu ve Ctrl+P yazıcısını sihirbazda seç.
4. Yazıcıyı aç. Program onu kendisi bulur, Windows Bluetooth ayarlarından eşleştirmen gerekmez.

Yazıcı aynı anda tek yere bağlanır. Bulunamıyorsa önce telefondaki uygulamasını kapat.

Dili **Ayarlar > Görünüm > Dil** bölümünden değiştirebilirsin.

## AykutTech uygulamaları

Mini Yazıcı işine yaradıysa [aykuttech.web.app](https://aykuttech.web.app/) adresindeki web uygulamalarına da bir bak:

- [CizAPP](https://cizapp.web.app/): Çizim yapıp not aldığın dijital defter.
- [Oda Kumbarası](https://oda-kumbarasi.web.app/): Ortak harcamaları ve borçları tek yerde takip edersin.
- [AykutTechPlay](https://aykuttechplay.web.app/): Tarayıcıda oynanan oyunlar.

## Gizlilik

Program internete bir şey göndermez, hesap istemez. Ayarlar ve baskı geçmişi bilgisayarında, `%LOCALAPPDATA%\MiniYazici` klasöründe durur.

## Kaynaktan derlemek

[.NET 10 SDK](https://dotnet.microsoft.com/download) gerekiyor. Kurulum dosyası üretmek için ayrıca [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
dotnet run --project src/MiniYazici
dotnet test tests/MiniYazici.Tests
.\kurulum\derle.ps1
```

Son komut `cikti\MiniYaziciKurulum.exe` dosyasını üretir.

Yeni bir dil eklemek istersen `src/MiniYazici.Core/Diller/en.json` dosyasına bak. Anahtarlar Türkçe metinler, karşılarında çevirileri var.

## MXW01 protokolü

Kendi programını yazacaklar için, PSM147 üzerinde denenmiş notlar:

- Servis `AE30`. Komutlar `AE01`'e yazılır, yanıtlar `AE02`'den gelir, görüntü `AE03`'e gider.
- Paket: `22 21 | komut | 00 | uzunluk (2 bayt, küçük uç önce) | veri | CRC8 | FF`. CRC8 yalnızca veri üzerinden, polinom `07`.
- Satır 384 nokta. 1 bitlik baskıda soldaki nokta baytın en düşük biti.
- Sıra: `A2` koyuluk, `A9` baskı isteği (yanıtın ilk baytı 0 ise kabul), görüntü verisi, `AD` veri bitti, ardından yazıcıdan `AA` baskı bitti.
- `A2` ısı değeri 0-255. Fabrika ayarı 93, 100-150 arası koyu. 150'nin üstü kağıda zarar verebilir.
- `A4` kağıdı geri sarar ve birimi milimetre. Nokta satırı sanıp 80 gönderince kağıt yaklaşık 77 mm geri gitti, çıktılar üst üste bindi.
- `A4` yanıtı hareket bitmeden geliyor. Hemen ardından gönderilen `A9` reddedilebilir, biraz bekleyip yeniden dene.
- `A1` durum yanıtında 3. bayt pil yüzdesi, 4. bayt sıcaklık, 6. bayt hata var mı, 7. bayt hata kodu (1 ve 9 kağıt yok, 4 aşırı ısınma, 8 pil zayıf). Saymaya 0'dan başla.
- 16 gri tonlu (4 bit) kip var ama denediğimiz yazıcıda soluk çıkıyor. Program bu yüzden fotoğrafları da 1 bit basıyor.

## Teşekkürler

Protokol bilgisinde şu projeler yol gösterdi: [jeremy46231/MXW01-catprinter](https://github.com/jeremy46231/MXW01-catprinter), [MaikelChan/CatPrinterBLE](https://github.com/MaikelChan/CatPrinterBLE), [clementvp/mxw01-thermal-printer](https://github.com/clementvp/mxw01-thermal-printer). Barkod ve QR için [ZXing.Net](https://github.com/micjahn/ZXing.Net) kullanılıyor.

Bu proje Polosmart ya da başka bir üreticiyle bağlantılı değil.

## Lisans

[MIT](LICENSE)
