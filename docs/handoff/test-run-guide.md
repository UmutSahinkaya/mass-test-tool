# MASS Test Aracı — Test Çalıştırma Kılavuzu

Bu kılavuz, MASS Head-End test aracını kullanarak TEDAŞ Ek-2.B onay testlerini çalıştırmak isteyen embedded/tesisat mühendisi için hazırlanmıştır.

## Cihaz Hazırlığı

1. **Modem + sayaç bağlantısı:** Modem ve sayaç fiziksel olarak bağlı ve çalışır durumda olmalı
2. **MQTT broker kaydı:** Cihaz, test ortamındaki MQTT broker'a bağlanmış ve `mass/response` topic'ine yazabiliyor olmalı
3. **Cihaz identification:** Cihaz ilk bağlandığında `mass/response` topic'ine identification mesajı göndermelidir (`operation: "identification"`)

## MQTT Topic Yapısı

| Yön | Topic | Amaç |
|-----|-------|------|
| HE → Cihaz | `mass/request/{DEVICE_FLAG}{DEVICE_SERIAL}` | Head-End komutları ve ACK'lar |
| Cihaz → HE | `mass/response` | Cihaz yanıtları |
| Cihaz → HE | `mass/alarm` | Cihaz alarm bildirimleri |

## Değişkenler

Test aracı aşağıdaki değişkenleri kullanır. UI'da **Device Flag** ve **Device Serial** girilir, diğerleri otomatik hesaplanır:

| Değişken | Kaynak | Örnek | Açıklama |
|----------|--------|-------|----------|
| `{DEVICE_FLAG}` | UI input | `MKL` | Cihaz üretici kodu |
| `{DEVICE_SERIAL}` | UI input | `MODEM00000001` | Cihaz seri numarası |
| `{DEVICE_TOPIC}` | Hesaplanır | `MKLMODEM00000001` | Publish topic = FLAG + SERIAL |
| `{TIMESTAMP}` | Sistem saati | `2026-06-05T12:00:00Z` | İlk request referenceId'si |
| `{LAST_REF}` | En son alınan referenceId | `a1b2c3d4...` | ACK için (kolaylık) |
| `{REF_N}` | N. adım referenceId'si | `a1b2c3d4...` | Belirli bir adımın referansı |

## Önerilen Test Sırası

Testleri 5 batch halinde çalıştırın. Her batch'ten sonra sonuçları kontrol edin.

### Batch I: Bağımsız Push Senaryoları

Cihazın kendi kendine mesaj gönderdiği senaryolar. HE sadece ACK döner.

| # | Senaryo | Beklenen |
|---|---------|----------|
| 01 | Cihaz Tanıma (identification) | Cihaz identification mesajı gelir → HE ACK basar |
| 02 | Nabız (heartbeat) | Cihaz heartbeat mesajı gelir → HE ACK basar |
| 12 | Alarm (kesinti/geldi) | Cihaz alarm mesajı gelir → HE ACK basar |

### Batch II: Bağımsız Request-Response

HE'nin istek gönderip cihazın yanıt verdiği senaryolar.

| # | Senaryo | Beklenen |
|---|---------|----------|
| 04 | OBIS Listesi | HE obis list request → cihaz OBIS listesi döner |
| 05 | Yönerge Listele | HE directive list request → cihaz yönerge listesi döner |
| 09 | Takvim Listele | HE schedule list request → cihaz takvim listesi döner |
| 13 | Log | HE log request → cihaz log kayıtlarını döner |
| 14 | Sayaç Tekrar Tara | HE rescanMeters → cihaz sayaç listesini döner |

### Batch III: Mutasyon (Bağımsız)

Cihazda durum değiştiren ama önkoşulsuz senaryolar.

| # | Senaryo | Beklenen |
|---|---------|----------|
| 03 | Yönerge Ekle | HE directive add → cihaz ekler ve onaylar |
| 07 | Takvim Ekle | HE schedule add → cihaz ekler ve onaylar |
| 16 | Röle Kontrol | HE relay open/close → cihaz röleyi kontrol eder |

### Batch IV: Bağımlı (Önkoşullu)

Daha önce eklenen yönerge/takvim üzerinde çalışır.

| # | Senaryo | Önkoşul | Beklenen |
|---|---------|---------|----------|
| 06 | Yönerge Çalıştır | #03 yapılmış olmalı | HE directive execute → cihaz çalıştırır |
| 11 | Yönerge Sil | #03 yapılmış olmalı | HE directive delete → cihaz siler |
| 10 | Takvim Sil | #07 yapılmış olmalı | HE schedule delete → cihaz siler |

### Batch V: Kompleks

Özel koşulları olan senaryolar.

| # | Senaryo | Özel Durum |
|---|---------|------------|
| 08 | Takvimsel Okuma | #07 yapılmış olmalı |
| 15 | MQTT-TCP Geçiş | Host/port placeholder değerler — **kendi sunucunuza göre düzenleyin** |
| 17 | Hard Reset | **30 saniye** reboot beklemesi var — cihaz gerçekten reboot eder ve yeniden identification gönderir |
| 18 | Anlık Bildirim Periyot | Bildirim periyodu ayarlanır |
| 19 | Özel Script | `scriptName` ve `parameters` placeholder — **vendor'a göre düzenleyin** |

## Özel Durumlar

### #12 Alarm (timeout: 120 saniye)

Alarm senaryosu cihazdan alarm gelmesini bekler. Cihaz alarm üretmezse test timeout'a düşer. Alarmı manuel tetiklemek için:
- Cihaza fiziksel kesinti yapın (enerjiyi kes/aç)
- Veya cihazın alarm üretmesini sağlayacak başka bir yöntem kullanın

Default timeout 30 saniyedir, alarm senaryosu için 120 saniyeye çıkarılmıştır.

### #15 Transport Switch (MQTT-TCP Geçiş)

Senaryo JSON'ındaki `host` ve `port` değerleri **vendor-specific placeholder**'dır. Cihazın geçiş yapacağı gerçek sunucu adresini girin:
- `Data/scenarios/scenario-15.json` dosyasını açın
- `host` ve `port` değerlerini kendi sunucu bilgilerinize göre düzenleyin

### #17 Hard Reset

Bu senaryo cihazı **gerçekten reboot** eder:
1. HE, hard reset komutu gönderir
2. Cihaz resetlenir ve **30 saniye** içinde reboot olur
3. Cihaz yeniden bağlandığında identification mesajı gönderir
4. HE identification'ı yakalar ve ACK basar

Test sırasında 30 saniyelik bekleme normaldir — sabırlı olun.

### #19 Özel Script

`scriptName` ve `parameters` alanları **vendor'a özel** placeholder değerler içerir:
- `Data/scenarios/scenario-19.json` dosyasını açın
- Kendi cihazınızın desteklediği script adını ve parametreleri girin

## Timeout Ayarları

Her senaryonun ilk publish adımında `timeoutSeconds` değeri bulunur:
- **Default:** 30 saniye
- **Alarm (#12):** 120 saniye
- Cihaz yavaş yanıt veriyorsa, ilgili senaryonun JSON dosyasında `timeoutSeconds` değerini artırın

## Sorun Giderme

| Sorun | Olası Neden | Çözüm |
|-------|-------------|-------|
| "MQTT connection failed" | Mosquitto çalışmıyor | `docker compose ps` ile kontrol et, `docker compose restart mosquitto` |
| Timeout | Cihaz yanıt vermiyor | Cihaz bağlantısını kontrol et, timeout değerini artır |
| "Unknown referenceId" (ACK 526) | referenceId eşleşmedi | Normal — cihazın gönderdiği referenceId ile HE'ninki farklıysa bu hatayı alırsınız |
| "Operation failed" (ACK 527) | Cihaz işlemi başaramadı | Cihaz loglarını kontrol et |
| Senario çalışmıyor | Önkoşul karşılanmamış | Batch sırasını takip ettiğinizden emin olun |
