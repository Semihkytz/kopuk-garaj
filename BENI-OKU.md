# Köpük Garaj İşletmesi (Unity)

Birinci şahıs oto yıkama işletmesi simülasyonu. Unity 6 (6000.6.4f1) ve Universal Render Pipeline (URP) ile yapıldı.

## Projeyi açmak

1. Unity Hub'ı aç.
2. **Add → Add project from disk** ile bu klasörü seç: `KopukGarajUnity`
3. Proje açılınca üst menüden **Köpük Garaj → Oyunu Başlat**'a tıkla.
   Sahne yoksa önce otomatik kurulur, sonra oyun başlar.

Sahneyi sıfırdan yeniden üretmek için **Köpük Garaj → Sahneyi Kur** menüsünü kullan. Bu işlem dokuları ve malzemeleri de yeniden oluşturur.
Tek başına çalışan `.exe` için **Köpük Garaj → Windows Sürümünü Derle** menüsünü kullan. Çıktı `Builds/Windows/KopukGaraj.exe` konumuna yazılır.

## Kontroller

| Tuş | İş |
|---|---|
| WASD, Shift | Yürü, koş |
| Fare | Etrafa bak (önce oyun ekranına tıkla) |
| Sol tık | Elindeki aleti kullan |
| 1-7 ya da tekerlek | Basınçlı su, köpük, jant spreyi, eldiven, havlu, cila, kil bar (kil bar seti alınınca) |
| X | Aletleri bırak: tabanca askıya döner, eldiven ve havlu cebe girer |
| E | Bilgisayar, tabela, koli, kova, bölme ekranı, tabanca askısı |
| E basılı tut | İç temizlik (aracın kapı ve bagaj yanında) |
| C | Çömel (alt kısımları yıkamak için) |
| Q | Taşıdığın koliyi bırak |
| Esc | Oyunu duraklat (ayarlar, ana menü, kaydet ve çık) |

## Yeni işletme

**Oyna → boş yuvada Yeni işletme** seçince oluşturma ekranı açılır:

- **Dükkân adı** (en fazla 26 harf). Ön cephe tabelasında, yol kenarındaki direk tabelada, reklam panosunda, ofis bilgisayarında, ekranın sol üstünde, gün sonu raporunda, müşteri yorumlarında ve kayıt yuvasında görünür. Uzun adlar tabelaya sığacak kadar küçülür. **Ad öner** hazır adlardan birini yazar. Boş bırakılırsa "Köpük Garaj" olur.
- **Adın**: karşılama mesajında ve kayıt yuvasında görünür.
- **Ten rengi** (6), **eldiven** (5 renk ya da eldivensiz) ve **iş kıyafeti** (7 renk). Birinci şahısta aleti tutan el, bilek ve kol bu renklerle görünür. Sağdaki önizleme seçimi hemen gösterir.

Eski sürümden kalan kayıtlar "Köpük Garaj" adıyla, siyah eldiven ve lacivert kıyafetle açılır.

## Bir iş günü

1. Ön kapının yanındaki **AÇIK/KAPALI** tabelasına gidip E ile dükkânı aç.
2. Müşteriler sokaktan gelip avludaki bekleme kutularına sıralanır. Boş bölme varsa araç içeri kendisi girer.
3. Aracı gerçek sırayla yıka:
   1. Basınçlı suyla ön yıkama yap.
   2. Köpük sık ve 15-20 saniye beklet.
   3. Eldivenle ov. Eldiven kirlenince kovada çalkala.
   4. Durula.
   5. Havluyla kurula.
   6. Hizmette cila varsa cila sür.
4. Bölmenin içindeki ekrana gidip E ile aracı teslim et. Ödeme, yıldız ve müşteri yorumu gelir.
5. Ofisteki bilgisayardan malzeme sipariş et. Kolileri teslimat alanından alıp rafa diz.
6. Saat 20:00'de dükkân kapanır. Araçlar bitince bilgisayardan **Günü bitir** ile gün sonu raporunu al.

### Hortum ve tabanca

- Her bölmede tavana asılı döner bir kol var. Basınçlı yıkama hortumu bu koldan sarkar, ucunda tabanca vardır. Kol tabancanın olduğu yöne döner, fazla hortumu makarası toplar.
- Tabanca kullanılmadığında makinenin araca bakan yüzündeki **askıda** durur. Bölmenin içindeyken 1 ya da 2'ye basınca ya da askıya gidip E'ye basınca eline alırsın. Ofisteyken 1'e basarsan bölmeye girdiğinde alırsın.
- Köpük lansı aynı tabancanın ucuna takılır, aynı hortumu kullanır.
- Hortum yerde sürünür, aracın etrafından dolaşır, kaportanın içinden geçmez. Bölmenin dışına yetmez: tabanca elindeyken kapıdan, ofise ya da yan bölmeye geçemezsin. Çıkmak için X'e bas, başka bir alete geç ya da tabancayı askıya as.
- Eldiven, havlu, cila, kil bar ve jant spreyi elde taşınır. Ofise girince ya da dışarı çıkınca cebe girer, eller boş kalır. Gün başında da eller boştur.
- Çırak da aynı hortumu kullanır. Bölmeye girince tabancayı askıdan alır. Sen o bölmenin tabancasını alırsan araç sana kalır.

### İlerleme: seviye, hedefler, sözleşmeler

- **Tecrübe ve seviye:** her teslim tecrübe puanı (TP) getirir. Pahalı hizmet, yüksek yıldız ve büyük araç daha çok TP verir. Ekranın sol üstündeki panelde seviye ve dolum çubuğu görünür. Bir sonraki seviye için gereken TP her seviyede 100 artar (1'den 2'ye 150 TP).
- **Seviyeyle açılanlar:**

| Seviye | Açılan |
|---|---|
| 1 | Hızlı ve Detaylı Dış Yıkama; pompa, köpük lansı, eldiven ve havlunun ilk geliştirmesi |
| 2 | Yıkama ve Cila hizmeti, çırak, yol kenarı reklam panosu |
| 3 | 2. yıkama bölmesi, kil bar seti, taksi durağı sözleşmesi |
| 4 | İç ve Dış Yıkama hizmeti, su yumuşatma filtresi, kurye firması sözleşmesi |
| 5 | En iyi kademe: 190 bar pompa, profesyonel köpük lansı, kuzu yünü eldiven, örgü havlu |
| 6 | Oto galeri sözleşmesi |
| 8 | İkinci şube (yakında) |

  Kilitli hizmeti müşteri istemez. Kilitli geliştirme ve çırak yönetim panelinde "Seviye N" diye görünür.
- **Günlük hedefler:** her sabah 3 hedef gelir. Biri hep "N araç teslim et", diğerleri rastgele: 5 yıldız, günlük gelir, çiziksiz teslim, lekeli aracı lekesiz teslim, müşteri kaçırmadan yıkama, büyük araç, yeni sadık müşteri, cilalı ya da iç-dış yıkamayı 4+ yıldızla teslim. Hedef bitince para ve TP hemen gelir. Seviye yükseldikçe hedef de ödül de büyür.
- **Araç büyüklüğü:** fiyat listesindeki ücret orta boy araç içindir. Küçük araç %10 ucuz, SUV ve station %20, pikap ve minibüs %40 pahalıdır, süreleri de uzundur. Bölme kartında ve kuyruk etiketinde ücret görünür.
- **Sözleşmeler** (yönetim paneli, Kariyer sekmesi): toplu müşteri. Gün içinde 16:00'ya kadar kabul edilir, araçlar dükkân açıkken aralıklarla gelir ve kuyrukta daha sabırlıdır. Hepsi istenen yıldızla teslim edilirse prim, TP ve itibar gelir. Biri bile kötü olursa prim yok, itibar düşer. Gün biterken yarım kalırsa sözleşme bozulur.

| Sözleşme | Seviye | Araç | Hizmet | Araç başı | Prim |
|---|---|---|---|---|---|
| Taksi durağı | 3 | 3 sarı taksi (tavanda TAKSİ lambası) | Hızlı dış yıkama, en az 3 yıldız | 200 ₺ | 900 ₺ |
| Kurye firması | 4 | 2 beyaz minibüs | Detaylı dış yıkama, en az 3 yıldız | 480 ₺ | 1.200 ₺ |
| Oto galeri | 6 | 2 araç | Yıkama ve cila, en az 4 yıldız | 720 ₺ | 2.000 ₺ |

- Eski kayıtlar açılınca seviye, o güne kadar yıkanan araç sayısından hesaplanır (araç başı 30 TP).

Müşteriler ve çırak gerçek insan modelleridir:
- Araç bölmeye girince sürücü iner ve ofisteki **müşteri bekleme** bankına yürür. Ya oturur ya da ayakta telefonuna bakar. Beyler erkek, hanımlar kadın modelle gelir. Aynı müşteri her gelişinde aynı görünür.
- Aracı teslim edince müşteri kalkar, geldiği yoldan aracına döner ve biner. Araç ancak o zaman çıkar, bu yüzden bölme birkaç saniye geç boşalır.
- Çırak aracın çevresinde durak durak dolaşır. Basınçlı su ve köpükte lansı iki eliyle tutar. Eldiven, havlu ve cilada eli araca uzanıp siler. Köpük beklerken ve boşta ofiste telefonuna bakar.

Kir, köpük, su, cila, kireç lekesi ve çizik aracın her noktasında ayrı tutulur:
- Kuru ya da kumlu boyaya eldiven sürersen çizik olur.
- Kendi kendine kuruyan su kireç lekesi bırakır.
- Cila yalnızca temiz ve kuru boyaya tutar.

## Ortak oyun (2-4 kişi)

Arkadaşlarınla aynı dükkânda çalışırsın. Kasa, araçlar, müşteriler, malzeme ve itibar ortaktır; dükkân, kuran kişinin kaydında ilerler.

- **Dükkânı açmak:** ana menü → **Ortak oyun** → **Kayıt seç ve dükkânı aç**. Ya da oyun içindeyken Esc → **Arkadaşlarını çağır**. Ekrana 6 haneli bir **davet kodu** çıkar (örnek `K7Q2XD`). Kod Esc menüsünde ve sol üstteki ortak oyun kartında da yazar; Esc menüsündeki düğmeyle kopyalanır.
- **Katılmak:** ana menü → **Ortak oyun** → davet kodunu ve adını yaz, görünüşünü seç (ten, eldiven, kıyafet), **Katıl**. Arkadaşın başka şehirde de olsa olur; modemde ayar gerekmez.
- Bağlantı Unity'nin aktarma sunucusu (Unity Relay) üzerinden geçer. Kurucu oyundan çıkınca kod geçersiz olur, bir sonraki açılışta yeni kod çıkar.
- **İnternet yoksa** ya da kod alınamazsa dükkân kendiliğinden yerel ağa açılır. O zaman aynı modemdekiler kod yerine kurucunun adresini yazar (örnek `192.168.1.20`, Ortak oyun ekranında yazar). İlk açılışta Windows güvenlik duvarı izin isterse **Erişime izin ver** de.
- **Geliştirici notu:** davet kodu için proje Unity Cloud'daki **Köpük Garaj** projesine bağlıdır (kuruluş `semihkaytaz`, proje kimliği `ef227e6e-fb4a-452d-8407-5603028c9ca0`, `ProjectSettings/ProjectSettings.asset` içindeki `cloudProjectId`). Bu alan silinirse oyun kod alamaz, yerel ağa düşer ve bunu söyler. Relay kullanımı cloud.unity.com → Köpük Garaj → Relay sayfasında görünür. Ücretsiz katman ayda ortalama 50 eş zamanlı oyuncuya kadardır.
- Bir bölmenin tabancasını aynı anda tek kişi tutar. Başkası tutarken eldivenle, havluyla ya da öbür bölmede yardım edebilirsin.
- Ortak oyunda Esc menüsü oyunu durdurmaz. Kurucu ana menüye dönerse dükkân kaydedilir ve herkesin bağlantısı kopar.

## Ayarlar ve kayıtlar

- **Ayarlar** ana menüden ya da Esc ile açılan duraklatma ekranından açılır: grafik kalitesi, çözünürlük, tam ekran, V-Sync, görüş açısı, fare hassasiyeti, fareyi ters çevirme, kamera sallanması, ana ses ve ortam sesleri. Ayarlar Windows kayıt defterinde (`HKCU\Software\KopukGaraj\Köpük Garaj`) saklanır.
- **Kayıt yuvaları:** 3 ayrı işletme tutulabilir. Oyun her teslimatta, siparişte ve gün sonunda kendiliğinden kaydeder. Ana menüye dönersen içinde olduğun gün sabahtan yeniden başlar.
- Kayıt dosyaları: `%USERPROFILE%\AppData\LocalLow\KopukGaraj\Köpük Garaj\Kayitlar\yuva1.json` (yuva2, yuva3).

## Dağıtım paketi

- `Builds/KopukGaraj-1.0.0-Windows.zip` (423 MB, 8 Aralık 2026, ortak oyun ve internet daveti dahil): arkadaşına gönderilecek ya da Steam'e yüklenecek hazır paket. Açılınca içindeki `KopukGaraj/KopukGaraj.exe` çalıştırılır.
- Pakete `..._BurstDebugInformation_DoNotShip` ve `..._BackUpThisFolder_ButDontShipItWithYourGame` klasörleri konmaz. Bunlar yalnızca hata ayıklama içindir.
- Yeni sürüm: **Köpük Garaj → Windows Sürümünü Derle**, sonra `Builds/Windows` klasörünü bu iki klasör olmadan sıkıştır.

### Otomatik test

```powershell
.\Builds\Windows\KopukGaraj.exe -autotest C:\test -screen-fullscreen 0 -screen-width 1600 -screen-height 900
```

Oyun kendi kendine bir aracı yıkar, çırak, ayarlar, duraklatma ve kayıt yuvalarını dener. Ekran görüntülerini ve `log.txt` dosyasını verilen klasöre yazar, son satır `TAMAM` olmalı. Test kendi kayıt klasörünü kullanır, senin kayıtlarına dokunmaz.

```powershell
.\Builds\Windows\KopukGaraj.exe -kimliktest C:\kimlik -screen-fullscreen 0 -screen-width 1920 -screen-height 1080
```

Yeni işletme ekranını doldurur, oyunu başlatır; eller, tabelalar, gün sonu raporu ve kayıt yuvası için ekran görüntüsü çeker, eski bir kaydın açılmasını dener. Son satır `TAMAM` olmalı, `HATA` satırı olmamalı.

```powershell
.\Builds\Windows\KopukGaraj.exe -insantest C:\insan -screen-fullscreen 0 -screen-width 1600 -screen-height 900
```

İki müşteri getirir. Araçtan inişi, bekleme bankını, çırağın lansla ve eldivenle yıkamasını, teslimde müşterinin aracına dönüp binmesini fotoğraflar. Son satır `TAMAM` olmalı, `HATA` satırı olmamalı.

```powershell
.\Builds\Windows\KopukGaraj.exe -hortumtest C:\hortum -screen-fullscreen 0 -screen-width 1600 -screen-height 900
```

Askıdaki tabancayı, aracın yanında, önünde ve arkasında hortumu, döner kolu fotoğraflar. Tabancayla kapıdan ve yan bölmeye yürümeyi dener (hortum yetmemeli), X ile bırakmayı ve eldivenle ofise girince ellerin boşalmasını denetler. Sonra tecrübe, seviye atlama, günlük hedefler ve taksi sözleşmesini dener. Son satır `TAMAM` olmalı, `HATA` satırı olmamalı.

```powershell
.\Builds\Windows\KopukGaraj.exe -coophost C:\ortak\kurucu -screen-fullscreen 0 -screen-width 1280 -screen-height 720
.\Builds\Windows\KopukGaraj.exe -coopjoin C:\ortak\katilan -coopip 127.0.0.1 -screen-fullscreen 0 -screen-width 1280 -screen-height 720
```

İnternet davetini denemek için ikisine de `-coopnet relay` ekle, katılana kurucunun kod dosyasını ver: `-coopcode C:\ortak\kurucu\kod.txt`.

Ortak oyun testi: iki pencere birlikte açılır (ikincisini ilkinden 1-2 saniye sonra başlat). Kurucu dükkânı açar, araç çağırır ve yıkar. Katılan bağlanır, kurucuyu izler, kurucunun elindeki tabancayı alamadığını, kurucu bırakınca alabildiğini, iki taraftaki kir ölçümlerinin aynı çıktığını, teslimi, siparişi ve koliyi rafa dizmeyi dener, sonra ayrılır. İki klasörde de son satır `TAMAM` olmalı, `HATA` satırı olmamalı.

## Steam görselleri

`SteamGorselleri/` klasöründe Steamworks'ün istediği ölçülerde hazır:

| Dosya | Steam'deki yeri |
|---|---|
| `kapsul_baslik_920x430.png` | Header Capsule |
| `kapsul_kucuk_462x174.png` | Small Capsule |
| `kapsul_ana_1232x706.png` | Main Capsule |
| `kapsul_dikey_748x896.png` | Vertical Capsule |
| `kutuphane_kapsul_600x900.png` | Library Capsule |
| `kutuphane_baslik_920x430.png` | Library Header |
| `kutuphane_kahraman_3840x1240.png` | Library Hero (yazısız) |
| `kutuphane_logo_1280x720.png` | Library Logo (saydam) |
| `ekran_goruntuleri/01...09.png` | Screenshots (1920x1080) |
| `_anahtar_gorsel_4k.png` | Kaynak görsel, Steam'e yüklenmez |

Steam istemcisinde görünen küçük simge (Client Icon, .ico) Steamworks'te ayrıca yüklenir; exe dosyasının içindeki simge oraya otomatik geçmez.

Ekran görüntülerini yeniden çekmek için:

```powershell
.\Builds\Windows\KopukGaraj.exe -steamshots C:\steam -screen-fullscreen 1 -screen-width 1920 -screen-height 1080
```

Kamera açılarını derlemeden değiştirmek için çıktı klasörüne `kamera.txt` koyulabilir (`anahtar = x y z` ya da `anahtar = sayı`). Anahtarlar `Assets/KopukGaraj/Scripts/StoreShots.cs` içinde.

Kapsüllerdeki logo yazı tipi: Roboto Black, [Apache 2.0](https://www.apache.org/licenses/LICENSE-2.0) lisanslı, ticari kullanıma açık.

## Projedeki araba modelleri

Hepsi [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) lisanslı. Lisans gereği yapımcı adları oyunun ana menüsünde yazılıdır, kaldırma. Steam sayfasına da aynı teşekkürü eklemek iyi olur.

| Dosya (`Assets/KopukGaraj/Models/`) | Oyundaki adı | Model ve yapımcı |
|---|---|---|
| `CarConcept/CarConcept.glb` | Konsept Spor | "Car Concept", Eric Chadwick, Darmstadt Graphics Group GmbH, 2024, [Khronos glTF Sample Assets](https://github.com/KhronosGroup/glTF-Sample-Assets) |
| `Milano95/Milano95.glb` | Milano Hatchback | [Milano '95 - Low poly model](https://sketchfab.com/3d-models/milano-95-low-poly-model-122a22d210234596ad23623588d0d166), Daniel Zhabotinsky |
| `Kiri10/Kiri10.glb` | Kiri Sedan | [Kiri '10 - Low poly model](https://sketchfab.com/3d-models/kiri-10-low-poly-model-7fd6e15785fa4aa9bfd6e31eb7c97ba6), Daniel Zhabotinsky |
| `Urban10/Urban10.glb` | Urban SUV | [Urban '10 - Low poly model](https://sketchfab.com/3d-models/urban-10-low-poly-model-2866efdfa943484391ef8313768e074d), Daniel Zhabotinsky |
| `Ace11/Ace11.glb` | Ace Hatchback | [Ace '11 - Low Poly model](https://sketchfab.com/models/055ff8a21b8d4d279debca089e2fafcd), Daniel Zhabotinsky |
| `Compact07/Compact07.glb` | Compact Mini | [Compact '07 - Low poly model](https://sketchfab.com/3d-models/compact-07-low-poly-model-25c6874d173a4f6ca63e150bbd505686), Daniel Zhabotinsky |
| `Sigil07/Sigil07.glb` | Sigil Station | [Sigil '07 - Low poly model](https://sketchfab.com/models/22abe5284d4c4b55920b8462eb24a8c1), Daniel Zhabotinsky |
| `Tozzo98/Tozzo98.glb` | Tozzo Sedan | [Tozzo '98 - Low poly model](https://sketchfab.com/models/d43bb748da364af2b3f0a9348365f0fb), Daniel Zhabotinsky |
| `Kiri94/Kiri94.glb` | Kiri Klasik | [Kiri '94 - Low Poly model](https://sketchfab.com/models/b92072c8cd9d4ee6b3c0be45de48223c), Daniel Zhabotinsky |
| `Conquer89/Conquer89.glb` | Conquer Pikap | [Conquer '89 Pickup - Low poly model](https://sketchfab.com/models/6c48c94be8974dc7a5932f697c0ba68f), Daniel Zhabotinsky |
| `Shvan92/Shvan92.glb` | Shvan Minibüs | [Shvan '92 - Low poly model](https://sketchfab.com/3d-models/shvan-92-low-poly-model-09d718c9cf72401b8534d265a06a803f), Daniel Zhabotinsky |

Daniel Zhabotinsky'nin arabaları kurgusaldır, marka ya da logo taşımaz. Sketchfab'dan "GLB, doku boyutu 2k" olarak indirildi.

Bütün arabaları oyunun içinde görmek için:

```powershell
.\Builds\Windows\KopukGaraj.exe -arabaturu C:\arabalar -screen-fullscreen 0 -screen-width 1600 -screen-height 900
```

Her model sırayla kirli hâlde bölmeye girer, önden ve yandan fotoğrafı ve ölçüleri klasöre yazılır.

## İnsan modelleri

Karakterler ve animasyonlar [Mixamo](https://www.mixamo.com)'dan (Adobe) senin hesabınla indirildi. Mixamo içerikleri oyunlarda ücretsiz ve ticari olarak kullanılabilir, isim yazma zorunluluğu yoktur. Ham model dosyaları oyundan ayrı, tek başına dağıtılamaz.

| Dosya (`Assets/KopukGaraj/Models/Insanlar/`) | Oyundaki yeri |
|---|---|
| `Brian.fbx`, `Josh.fbx`, `Joe.fbx` | Erkek müşteriler ("Bey") |
| `Elizabeth.fbx`, `Martha.fbx`, `Kate.fbx` | Kadın müşteriler ("Hanım") |
| `Remy.fbx` | Çırak |
| `Animasyon/Yuru.fbx`, `Bekle.fbx`, `Mesaj.fbx`, `Otur.fbx`, `Puskurt.fbx` | Yürüme (yerinde), nefes alarak bekleme, ayakta mesajlaşma, oturarak bekleme, tüfek nişan duruşu (lans tutarken) |

Animasyonlar "Without Skin" olarak Kate üzerinde indirildi, Humanoid iskelet sayesinde her karaktere uyar.

Model ekledikten ya da değiştirdikten sonra **Köpük Garaj → İnsan Modellerini Hazırla**'ya bas. Bu komut:
- Modelleri Humanoid yapar, dokuları `Doku/` klasörüne çıkarıp 1K'ya indirir.
- URP malzemeleri kurar (saç ve kirpik kesik saydam).
- `Resources/Insanlar` klasörüne prefablar ve ortak animasyon denetleyicisini (`Insan.controller`) yazar.

Yeni bir müşteri modeli eklersen adını `Scripts/Musteriler.cs` içindeki `Men` ya da `Women` listesine de ekle.

## Sketchfab'dan araba eklemek

1. Sketchfab'da indirilebilir, CC BY ya da CC0 lisanslı bir araba bul. Markalı (BMW, Ferrari vb.) modelleri ticari oyunda kullanma.
2. **Download 3D Model → GLB** ile indir.
3. Dosyayı `Assets/KopukGaraj/Models/<Ad>/<Ad>.glb` olarak koy. Ad boşluksuz olsun.
4. **Köpük Garaj → Araba Modellerini Hazırla**'ya bas.
5. Oyunda görünecek adı `Scripts/CarAgent.cs` içindeki `DisplayNames` listesine, yapımcıyı ana menü yazısına ve bu dosyaya ekle.

Boyanın değişmesi için gövde malzemesinin adında "paint", "boya" ya da "bodymat" geçmeli. Teker parçalarının adında "wheel" geçmeli.

## Asset Store'dan araba eklemek

1. Tarayıcıda [assetstore.unity.com](https://assetstore.unity.com) adresine kendi Unity hesabınla gir.
2. Arama kutusuna "car" yaz, sol taraftan **Pricing → Free** ve **3D → Vehicles** filtrelerini seç.
3. Gerçekçi görünen bir paketi aç ve **Add to My Assets** düğmesine bas.
4. Unity'de **Window → Package Manager → My Assets** bölümünden paketi bul, **Download** sonra **Import** de.
5. Paketin içindeki araba modelini (.fbx/.glb) `Assets/KopukGaraj/Models` altına bir klasöre taşı.
6. Üst menüden **Köpük Garaj → Araba Modellerini Hazırla**'ya bas. Araç ölçeklenir, yönü düzeltilir ve `Resources/Cars` klasörüne eklenir.

Ya da paketin hazır araba prefabını doğrudan `Assets/KopukGaraj/Resources/Cars` klasörüne sürükleyebilirsin.

## Gerçek araba modelleri eklemek (önemli)

Oyun, `Assets/KopukGaraj/Resources/Cars` klasöründeki **her araba prefabını** otomatik olarak müşteri ve yoldan geçen araç olarak kullanır. Klasör boşken oyun, kodla üretilen yedek arabaları kullanır.

Gerçekçi görünüm için:

1. Unity Asset Store'dan (Window → Package Manager → My Assets) ya da lisansı izin veren başka bir kaynaktan bir araba modeli paketi indir ve projeye aktar.
2. Paketteki araba **prefab**ını `Assets/KopukGaraj/Resources/Cars` klasörüne sürükle. Bunu her araba için tekrarla.
3. Oyunu başlat.

Modelin uyması gerekenler:
- **Ön taraf +Z yönüne bakmalı.** Unity'deki çoğu araba paketi böyledir.
- **Ölçek metre cinsinden olmalı.** Bir araba yaklaşık 4,5 m uzunluğunda görünmeli.
- **Tekerlek parçalarının adında "wheel" geçmeli ve parçaların merkezinde dönmeli.** Böyle değilse tekerlekler dönmez, ama yıkama yine çalışır.

Oyunun kendiliğinden yaptıkları:
- Modelin sürüş betiklerini, fizik bileşenlerini, kameralarını ve ışıklarını kapatır.
- Modelin "Read/Write" ayarını açar. Bu ayar, proje açıkken içe aktarılan modellerde otomatik açılır. Önceden aktarılmış bir model varsa üzerine sağ tıklayıp **Reimport** yap.

Kir sistemi modelin dokularına ya da UV haritasına ihtiyaç duymaz. Aracın çevresindeki 4 cm'lik bir 3B ızgara üzerinden çalışır, bu yüzden her modelle uyumludur.

## Klasörler

- `Assets/KopukGaraj/Scripts` – oyun kodu (oyuncu, aletler, yıkama, müşteriler, ekonomi, arayüz)
- `Assets/KopukGaraj/Shaders/WashOverlay.shader` – kir, köpük, su ve cila katmanı
- `Assets/KopukGaraj/Editor/SceneBuilder.cs` – sahneyi kuran menü
- `Assets/KopukGaraj/Textures`, `Materials`, `Scenes` – sahne kurucunun ürettikleri
- `Assets/KopukGaraj/Resources/Cars` – kendi araba modellerin buraya
- `Assets/KopukGaraj/Models/Insanlar` – Mixamo karakterleri ve animasyonları; hazırlanmış prefablar `Resources/Insanlar` içinde

## Dokular ve gökyüzü

Assets/KopukGaraj/PolyHaven klasöründeki fotoğraf dokuları (concrete_floor_worn_001, long_white_tiles, concrete_wall_008, corrugated_iron_02, asphalt_02, floor_tiles_06, patio_tiles) ve gökyüzü ışığı (learner_park HDRI) [Poly Haven](https://polyhaven.com)'dan alındı, CC0 lisanslıdır. Konsept görseller Konsept/ klasöründe.

