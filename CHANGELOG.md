# Değişiklik Günlüğü (Changelog)

Bu projedeki tüm önemli değişiklikler bu dosyada belgelenmektedir.  
Format, [Keep a Changelog](https://keepachangelog.com/tr/1.0.0/) standardına dayanmakta olup, bu proje [Semantic Versioning (SemVer 2.0)](https://semver.org/lang/tr/) sürümleme kurallarına uymaktadır.

---

## [2.0.36] - 2026-12-30

- **İndirme yakalama:** Dosya yerine web sayfası (`.aspx` vb.) inebiliyordu. Artık sayfadaki gerçek dosya ya da tarayıcının ulaştığı adres kullanılıyor.
- **Dosya kaybolmuyor:** Uygulama adresten dosya alamıyorsa indirme tarayıcıda devam ediyor. Eklentinin güncellenmesi gerekir.
- **DRM uyarısı:** İlgisiz hatalar "DRM korumalı" diye gösterilebiliyordu; düzeltildi.

---

## [2.0.35] - 2026-12-22

- **Eklenti:** Alt+Tab sonrasında Alt baypası açık kalıp indirmelerin yakalanmamasına yol açabiliyordu; düzeltildi. Eklentinin güncellenmesi gerekir.
- **Kategoriler:** Boş bir kategori seçilince liste "Tümü"ne dönüyordu; artık seçili kategori korunuyor.
- **Turbo MP3:** İndirme yakalanınca ana pencere açılmıyor; başlatılamazsa bildirim çıkıyor.
- **Kaldırma kısayolu:** Kurulu sürümde Başlat menüsüne FDownloader'ı kaldırma kısayolu ekleniyor.

---

## [2.0.34] - 2026-12-21

- **Üst çubuk:** Butonlar ikonlu ve açıklamalı (tooltip) hale getirildi; dar pencerede çakışma giderildi.
- **Turbo MP3:** Liste parametreli video bağlantıları yalnızca tek video olarak iniyor.
- **Güncelleme:** Eski bir GitHub sürümü yanlışlıkla "yeni sürüm" olarak gösterilmiyordu; sürümler artık gerçekten karşılaştırılıyor.

---

## [2.0.33] - 2026-12-18

- **WeTransfer:** Yeni WeTransfer indirme adresleri FDownloader'a aktarılırken 404 hatası veriyordu; bu adresler artık tarayıcıya bırakılıyor. Düzeltme eklentidedir, eklentinin güncellenmesi gerekir.

---

## [2.0.32] - 2026-12-16

- **Hata mesajları:** İndirme hatalarında gerçek sebep gösteriliyor; tamamlanan dosya yanlışlıkla "başarısız" sayılmıyor.
- **Devam ettirme:** Ani kapanma sonrası yarım indirmeler eksiksiz tamamlanıyor.
- **Hız sınırı:** 64 KB/s altındaki sınırda indirmenin kilitlenmesi giderildi.
- **Siteler:** Hotlink reddi (403), ara indirme sayfaları ve YouTube'un geçici 403 hatası çözüldü.
- **Güvenlik:** Tarayıcı eklentisi ile uygulama arasındaki istekler anahtarla doğrulanıyor. Eklenti sürümü uygulamayla eşitlendi.

---

## [1.5.7] - 2026-11-06

### İyileştirildi & Düzeltildi
- **Torrent Seçimli İndirme:** Parça ve dosya seçiminde yalnızca seçilen dosyaların net boyutu ve doğru tahmini kalan süresi hesaplanacak şekilde güncellendi.
- **Tarayıcı Entegrasyonu:** Alt tuşu basılı tutulduğunda indirmeyi tarayıcıya bırakma (baypas) mekanizması hem eklenti hem de masaüstü tarafında kusursuzlaştırıldı.
- **Çoklu Dil (i18n):** İngilizce dil seçildiğinde durum çubuğu, hız sınırları, eklenti bekleme rozeti, tablo başlıkları ve alt bilgi kartlarındaki metinlerin anlık güncellenmesi tamamlandı.
- **Arayüz & Yerleşim:** Durum çubuğundaki taşma sorunları giderildi, görsel hizalamalar optimize edildi.
- **Eklenti Sürümü:** Tarayıcı eklentisi sürümü masaüstü uygulaması ile eşitlenerek `v1.5.7` yapıldı.

---

## [1.5.0] - 2026-11-04

### Eklendi
- **Çok Parçalı İndirme Motoru:** HTTP/HTTPS bağlantılarını dinamik parçalara (segment) ayırarak paralel indirme altyapısı.
- **BitTorrent İstemcisi:** Magnet linkleri ve `.torrent` dosyaları için parça seçimi, eş takibi ve sıralı medya indirme (Streaming modu).
- **Akıllı Medya Yakalayıcı:** Web sitelerindeki video ve ses akışlarını yt-dlp ile yakalama desteği.
- **Otomatik Arşiv Açma:** İndirilen ZIP, RAR, 7Z ve TAR arşivlerini otomatik klasöre çıkarma ve şifreli arşivler için parola sorma desteği.
- **Ağ Adaptörü Kilidi (VPN Kill-Switch):** İndirmeleri yalnızca seçili ağ kartına bağlama ve bağlantı koptuğunda anında koruma sağlama.
- **Site & Galeri Yakalayıcı:** Bir web sayfasındaki tüm medya ve doküman bağlantılarını toplu tarama.
- **Toplu İndirme Desteği:** Sayısal ve harf aralıklı URL desenlerini (`[01-20]`, `[a-z]`) ayrıştırma ve kuyruğa alma.
- **Kullanıcı Deneyimi & Tasarım:**
  - 3 adımlı İlk Açılış Sihirbazı (`FirstRunWizard`).
  - Dinamik i18n çoklu dil desteği (Türkçe ve İngilizce).
  - 5 zengin renk teması (Okyanus Mavisi, Siber Mor, Platin Gri, Aydınlık, Yüksek Kontrast).
  - Ekran okuyucu (AutomationProperties) ve tam klavye navigasyonu (Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+P, Space, F1).
  - Ayarları varsayılana sıfırlama, JSON dışa ve içe aktarma araçları.
  - Windows uyku engelleme (`SetThreadExecutionState`) ve çıkışta aktif indirme koruma uyarısı.
- **Güvenlik:**
  - Proxy şifreleri ve site kimlik bilgileri için Windows DPAPI koruması (`SiteCredentialManager`).
  - Tehlikeli dosya uzantıları (`.exe`, `.bat`, `.cmd` vb.) ve Windows Zone.Identifier (Mark-of-the-Web) güvenlik etiketleri.
- **Dağıtım:**
  - Velopack otomatik güncelleme ve kurulum altyapısı.
  - Windows Package Manager (winget) resmi manifestleri.
  - Sürümlerde otomatik SHA-256 doğrulama hash listesi (`SHA256SUMS.txt`).

---

## [1.0.0] - 2026-10-12

### Eklendi
- FDownloader ilk kararlı masaüstü sürümü (.NET 9 & Avalonia UI).
- Temel tek parçalı HTTP indirme ve yerel SQLite görev veritabanı.
