# MASS Test Tool

TEDAŞ MASS Head-End onayı için test yazılımı. Ek-2.B'deki 19 senaryoyu adım adım çalıştırır.

## Prerequisites

- **Docker Desktop** (önerilen) — ya da
- **.NET 10 SDK** + **Mosquitto MQTT broker** (manuel kurulum)

## Quick Start

### Docker (önerilen)

```bash
git clone <repo-url>
cd mass-test-tool
docker compose up
```

Ardından tarayıcıda aç: **http://localhost:5270**

### Manuel Kurulum

```bash
# 1. Mosquitto'yu başlat (port 1883)
mosquitto -c mosquitto.conf

# 2. Uygulamayı başlat
dotnet run --project src/MassTestTool
```

Ardından tarayıcıda aç: **http://localhost:5254**

> ⚠️ **Port uyarısı:** Docker'da **5270**, local `dotnet run`'da **5254**. Docker compose `5270:8080` mapping kullanır.

## UI Kullanımı

1. **Device Flag** ve **Device Serial** gir (örn: `MKL` / `MODEM00000001`)
2. **Senaryo** dropdown'dan seç
3. **Run** butonuna bas
4. Adım adım sonuçları **SignalR real-time** ile izle
   - Her adım: publish → wait → response → ack → assert
   - Geçen/Kalan adımlar anlık görünür
   - Sonuç: ✅ PASS / ❌ FAIL / ⚠️ KISMİ

## Senaryolar

19 TEDAŞ MASS senaryosu (Ek-2.B):

| Grup | # | Senaryo |
|------|---|---------|
| Bağımsız Push | 01 | Cihaz Tanıma (identification) |
| | 02 | Nabız (heartbeat) |
| | 12 | Alarm (kesinti/geldi) |
| Bağımsız Req-Res | 04 | OBIS Listesi |
| | 05 | Yönerge Listele |
| | 09 | Takvim Listele |
| | 13 | Log |
| | 14 | Sayaç Tekrar Tara |
| Mutasyon | 03 | Yönerge Ekle |
| | 07 | Takvim Ekle |
| | 16 | Röle Kontrol |
| Bağımlı | 06 | Yönerge Çalıştır (#3'e bağlı) |
| | 10 | Takvim Sil (#7'ye bağlı) |
| | 11 | Yönerge Sil (#3'e bağlı) |
| Kompleks | 08 | Takvimsel Okuma (#7'ye bağlı) |
| | 15 | MQTT-TCP Geçiş |
| | 17 | Hard Reset (30s reboot) |
| | 18 | Anlık Bildirim Periyot |
| | 19 | Özel Script |

Detaylı senaryo dökümanı: [Data/scenarios/README.md](Data/scenarios/README.md)

## MQTT Topic Yapısı

| Yön | Topic | Amaç |
|-----|-------|------|
| HE → Cihaz | `mass/request/{DEVICE_TOPIC}` | Head-End komutları ve ACK'lar |
| Cihaz → HE | `mass/response` | Cihaz yanıtları |
| Cihaz → HE | `mass/alarm` | Alarm bildirimleri |

`{DEVICE_TOPIC}` = `{DEVICE_FLAG}{DEVICE_SERIAL}` (örn: `MKLMODEM00000001`)

## Stack

- **.NET 10** Blazor Server (Interactive Server rendering)
- **MQTTnet 4.x** — MQTT client
- **SignalR** — Real-time UI updates
- **xUnit + bUnit + FluentAssertions** — 71 test (19 E2E + 19 smoke + 32 unit + 1 bugfix)

## Test

```bash
dotnet test
# 71/71 passing
```

## Proje Yapısı

```
mass-test-tool/
├── src/MassTestTool/         # Blazor Server uygulaması
│   ├── Services/             # MqttConnectionService, TestRunnerService
│   ├── Components/Pages/     # TestRunner.razor (ana UI)
│   └── Program.cs
├── tests/MassTestTool.Tests/ # xUnit + bUnit testleri
├── Data/scenarios/           # 19 JSON senaryo dosyası
├── docs/handoff/             # Test talimatı ve rapor şablonu
├── Dockerfile
├── docker-compose.yml
└── mosquitto.conf
```

## El Teslim Dökümanları

- [Test Çalıştırma Kılavuzu](docs/handoff/test-run-guide.md)
- [Test Rapor Şablonu](docs/handoff/test-report-template.md)
