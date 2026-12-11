# 🧽 Köpük Garaj — Oto Yıkama İşletmesi Simülasyonu

Birinci şahıs oto yıkama işletmesi simülasyonu. Dükkânı açıyorsun, gelen araçları gerçek yıkama sırasıyla (ön yıkama → köpük → eldivenle ovma → durulama → kurulama → cila) temizliyorsun, malzeme sipariş edip rafları dolduruyor, seviye atlayıp işletmeni büyütüyorsun.

![Basınçlı yıkama](EkranGoruntuleri/asama4_yakindan_jet.png)

| | |
|---|---|
| ![Yıkama bölmesi konsepti](Konsept/01_yikama_bolmesi.png) | ![Dış avlu konsepti](Konsept/02_dis_avlu.png) |

## Teknolojiler
- **Unity 6** (6000.6.4f1), **URP**, yeni **Input System**
- C# — 46 betik (oyun döngüsü, müşteri akışı, ekonomi, kayıt sistemi, editör araçları)
- Özel shader (`WashOverlay`) ile araç üzerinde kir ve köpük katmanları

## Öne çıkan sistemler
- **Gerçekçi yıkama akışı:** her aşama ayrı aletle yapılır, köpüğün bekleme süresi var, kirlenen eldiven kovada çalkalanır.
- **Fizik tabanlı hortum:** tavandaki döner koldan sarkar, yerde sürünür, aracın içinden geçmez; makarası fazlasını toplar.
- **İşletme yönetimi:** müşteri sırası, malzeme siparişi ve stok, gün sonu raporu, müşteri yorumları ve yıldızlar.
- **İlerleme:** tecrübe puanı, seviyeyle açılan aletler/hizmetler, çırak çalıştırma.
- **İşletme oluşturma:** dükkân adı tabelalara, reklam panosuna ve raporlara işlenir.

## Projeyi açmak
Ayrıntılı oynanış ve kurulum: [BENI-OKU.md](BENI-OKU.md)

> **Not:** 3B karakter/araç modelleri (`Assets/KopukGaraj/Models`, ~830 MB) ve Poly Haven dokuları boyut ve lisans nedeniyle depoda yok. Depo; kodu, sahneleri, materyalleri ve shader'ları içerir.

## Kontroller
WASD hareket · Fare bak · Sol tık alet kullan · 1-7 alet seç · E etkileşim · C çömel · Esc menü
