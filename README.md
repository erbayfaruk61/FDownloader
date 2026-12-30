# FDownloader - Yeni Nesil İndirme Yöneticisi

<p align="center">
  <img src="src/FDownloader.App/Assets/logo.png" alt="FDownloader Logo" width="128" height="128" />
</p>

<p align="center">
  <strong>Yüksek performanslı, modern, çok kanallı ve akıllı masaüstü indirme yöneticisi.</strong>
</p>

<p align="center">
  <a href="https://github.com/erbayfaruk61/FDownloader/releases/latest">
    <img src="https://img.shields.io/github/v/release/erbayfaruk61/FDownloader?style=for-the-badge&logo=github&color=10B981" alt="En Son Sürüm" />
  </a>
  <img src="https://img.shields.io/badge/.NET-9.0-512BD4?style=for-the-badge&logo=dotnet" alt=".NET 9" />
  <img src="https://img.shields.io/badge/Arayüz-Avalonia_UI-8A2BE2?style=for-the-badge" alt="Avalonia UI" />
  <img src="https://img.shields.io/badge/Platform-Windows-0078D6?style=for-the-badge&logo=windows" alt="Windows" />
  <img src="https://img.shields.io/badge/Lisans-MIT-blue?style=for-the-badge" alt="MIT Lisansı" />
</p>

<p align="center">
  <img src="https://img.shields.io/badge/bittorrent--client-0A84FF?style=flat-square" alt="bittorrent-client" />
  <img src="https://img.shields.io/badge/torrent--client-0A84FF?style=flat-square" alt="torrent-client" />
  <img src="https://img.shields.io/badge/magnet-0A84FF?style=flat-square" alt="magnet" />
  <img src="https://img.shields.io/badge/download--manager-0A84FF?style=flat-square" alt="download-manager" />
  <img src="https://img.shields.io/badge/download--accelerator-0A84FF?style=flat-square" alt="download-accelerator" />
  <img src="https://img.shields.io/badge/file--downloader-0A84FF?style=flat-square" alt="file-downloader" />
  <img src="https://img.shields.io/badge/idm--alternative-0A84FF?style=flat-square" alt="idm-alternative" />
  <img src="https://img.shields.io/badge/internet--download--manager-0A84FF?style=flat-square" alt="internet-download-manager" />
  <img src="https://img.shields.io/badge/video--downloader-0A84FF?style=flat-square" alt="video-downloader" />
  <img src="https://img.shields.io/badge/youtube--downloader-0A84FF?style=flat-square" alt="youtube-downloader" />
  <img src="https://img.shields.io/badge/playlist--downloader-0A84FF?style=flat-square" alt="playlist-downloader" />
  <img src="https://img.shields.io/badge/m3u8--downloader-0A84FF?style=flat-square" alt="m3u8-downloader" />
  <img src="https://img.shields.io/badge/yt--dlp-0A84FF?style=flat-square" alt="yt-dlp" />
</p>

<p align="center">
  <a href="https://github.com/erbayfaruk61/FDownloader/releases/latest/download/FDownloader-win-Setup.exe">
    <img src="https://img.shields.io/badge/Hemen_İndir-FDownloader--win--Setup.exe-success?style=for-the-badge&logo=windows&logoColor=white" height="38" alt="Windows Kurulumunu İndir" />
  </a>
  &nbsp;
  <a href="https://github.com/erbayfaruk61/FDownloader/releases/latest/download/FDownloader-Browser-Extension.zip">
    <img src="https://img.shields.io/badge/Tarayıcı_Eklentisi-.ZIP_İndir-0284C7?style=for-the-badge&logo=googlechrome&logoColor=white" height="38" alt="Tarayıcı Eklentisini İndir" />
  </a>
</p>

---

## 📸 Ekran Görüntüleri

<p align="center">
  <strong>Ana Görev Paneli & Koyu Tema Görünümü</strong><br>
  <img src="docs/images/main-ui.png" alt="FDownloader Ana Ekranı" width="900" />
</p>

<p align="center">
  <img src="docs/images/settings-browser.jpg" alt="Tarayıcı Entegrasyonu ve Ayarlar" width="445" />
  &nbsp;
  <img src="docs/images/update-dialog.png" alt="Akıllı Otomatik Güncelleyici ve Sürüm Notları" width="445" />
</p>

---

## 🚀 Öne Çıkan Özellikler (v2.0.36)

* ⚡ **Çok Kanallı & Parçalı Hızlı İndirme:** Dinamik parçalı motor, tam bant genişliği kullanımı ve kayıpsız indirme devam ettirme (Lossless Resume).
* 🌊 **BitTorrent & Magnet Desteği:** Magnet linkleri ve `.torrent` dosyaları, sıralı indirme (Streaming modu), ön izlemeli dosya seçimi ve gelişmiş Seeding (0.50x paylaşım oranı ve tek tıkla durdurma) kontrolleri.
* 🎥 **Gelişmiş Medya & Video İndirici:** yt-dlp altyapısıyla 4K/2K/1080p/720p çözünürlük seçimi, canlı yayın/HLS akışları, otomatik MP3 (320-128 kbps) dönüştürme ve altyazı desteği.
* 🧩 **Tarayıcı Eklentisi & Yüzen Yakalayıcı:** Chrome, Edge, Brave, Opera ve Firefox üzerinden doğrudan indirme ve video yakalama (Floating Grabber). Dosya yerine web sayfası gelirse gerçek dosya bulunur; alınamazsa indirme tarayıcıda devam eder.
* 🔒 **Dosya Bütünlüğü & Hash Doğrulama:** İndirilen dosyalar için anlık MD5, SHA-1 ve SHA-256 hesaplama ve eşleştirme kontrolü.
* 📦 **Otomatik Arşiv Açıcı & Şifre Desteği:** ZIP, RAR, 7Z ve TAR arşivlerini otomatik çıkartma, parola korumalı arşiv çözümü ve güvenlik filtreleri.
* 🛡️ **Ağ Adaptörü Kilidi & VPN Koruma:** İndirmeleri belirli bir ağ kartına veya VPN'e bağlama; bağlantı koptuğunda indirmeleri güvenle durdurma.
* 🕸️ **Site & Galeri Yakalayıcı:** Web sayfalarındaki tüm görsel, video, ses ve belgeleri tek tıkla tarayıp toplu indirme.
* 🌙 **Uyku Modu Engelleme:** Aktif indirmeler devam ederken bilgisayarın uykuya veya beklemeye geçmesini engelleme.
* ⏱️ **Zamanlayıcı & Akıllı Hız Sınırlayıcı:** Belirli saatlerde otomatik indirme planlama ve dinamik bant genişliği kısıtlama.
* 🔄 **Onaylı Güncelleme & Sürüm Notları:** Yeni sürümleri denetleme, indirmeden önce değişiklik günlüğünü (Changelog) gösterme ve onaylı güncelleme.
* 🖥️ **Sistem Tepsisi (Tray) & Pano İzleyici:** Panoya kopyalanan linkleri anında algılama, bildirim alanı entegrasyonu ve Windows ile başlama.
* 🎨 **Modern Temalar & Çoklu Dil:** Koyu/açık renk temaları, akıcı Avalonia UI arayüzü, Türkçe ve İngilizce dil seçeneği.

---

## 📥 Kurulum & Kullanım

1. [En Son Sürümü İndirin (FDownloader-win-Setup.exe)](https://github.com/erbayfaruk61/FDownloader/releases/latest/download/FDownloader-win-Setup.exe).
2. İndirilen kurulum dosyasını çalıştırın.
3. Masaüstü ve Başlat Menüsü kısayolları otomatik oluşturulur.

---

## 🧩 Tarayıcı Eklentisi Kurulumu

Tarayıcınızdaki indirmelerin ve videoların doğrudan FDownloader tarafından yakalanması için:

1. [Releases](https://github.com/erbayfaruk61/FDownloader/releases/latest) sayfasından `FDownloader-Browser-Extension.zip` dosyasını indirin ve bir klasöre çıkartın *(veya uygulama içindeki **Ayarlar > Tarayıcı** sekmesinden "Eklenti Klasörünü Aç" butonuna basın)*.
2. Tarayıcınızda eklentiler sayfasını açın:
   - **Chrome / Brave / Opera:** `chrome://extensions`
   - **Microsoft Edge:** `edge://extensions`
3. Sağ üst köşedeki **Geliştirici Modu (Developer Mode)** anahtarını etkinleştirin.
4. Sol üstteki **Paketlenmemiş Öğe Yükle (Load unpacked)** butonuna basarak çıkarttığınız klasörü seçin.

---

## ⚖️ Yasal Uyarı ve Sorumluluk Reddi

FDownloader, kullanıcılara genel amaçlı dosya ve içerik indirme kolaylığı sağlayan açık kaynaklı bir araçtır. Telif haklarına, fikri mülkiyet yasalarına ve ziyaret edilen web sitelerinin hizmet şartlarına uymak tamamen kullanıcının kendi sorumluluğundadır. FDownloader, DRM veya şifreleme ile korunan içeriklerin aşılmasına yönelik herhangi bir mekanizma içermez ve desteklemez.

---

## 📜 Krediler & Teşekkürler

FDownloader aşağıdaki açık kaynak teknolojiler ve projeler üzerine inşa edilmiştir:

* [Avalonia UI](https://avaloniaui.net/) - Çapraz platform masaüstü arayüz çatısı.
* [MonoTorrent](https://github.com/alanmcgovern/monotorrent) - BitTorrent protokol kütüphanesi.
* [yt-dlp](https://github.com/yt-dlp/yt-dlp) - Video ve ses işleme motoru.
* [SharpCompress](https://github.com/adamhathcock/sharpcompress) & [7-Zip](https://www.7-zip.org/) - Arşiv ayrıştırma motorları.
* [Velopack](https://velopack.io) - Modern kurulum ve güncelleme dağıtım çerçevesi.
* Ayrıntılı lisans bildirimleri için: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) | Gizlilik politikası için: [docs/GIZLILIK.md](docs/GIZLILIK.md)

---

## 📄 Lisans

Bu proje [MIT Lisansı](LICENSE) kapsamında geliştirilmektedir.







