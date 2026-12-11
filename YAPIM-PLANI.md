# Köpük Garaj: Gerçekçilik Yapım Planı

Hedef görünüm `Konsept/` klasöründeki iki görsel: ıslak beton zeminli yıkama bölmesi ve akşamüstü ışığındaki dış avlu.

## Aşama 1: Görsel gerçekçilik (bitti)

| İş | Durum |
|---|---|
| Konsept görseller (bölme içi, dış avlu) | Bitti |
| Gerçek fotoğraf tabanlı PBR dokular (Poly Haven, CC0): beton zemin, beyaz fayans, boyalı beton duvar, oluklu sac cephe, asfalt, ofis seramiği, kaldırım | Bitti |
| Gerçek gökyüzü ışığı (HDRI, akşamüstü): ortam ışığı ve yansımalar gökyüzünden gelir | Bitti |
| Islak zemin: su birikintileri, yansıma; yıkama yaptıkça zemin ıslanır | Bitti |
| Dantel gibi delikli, akan köpük görünümü | Bitti |
| Ekranda eldivenli eller (Aşama 6'da renkleri oyuncunun seçimine bağlandı) | Bitti |
| Bölmelere kimyasal rafları, uzun LED şeritler | Bitti |
| Dışarıda gerçekçi apartman cepheleri | Bitti |

## Aşama 2: Araçlar (bitti)

| İş | Durum |
|---|---|
| 10 yeni günlük araba (Sketchfab, Daniel Zhabotinsky, CC BY 4.0): Milano ve Ace hatchback, Kiri, Kiri Klasik ve Tozzo sedan, Urban SUV, Compact Mini, Sigil station, Conquer pikap, Shvan minibüs. Car Concept ile birlikte 11 model. | Bitti |
| Her araba müşterinin rengine boyanır, tekerleri döner, kir ve köpük katmanı her modelde çalışır | Bitti |
| Hazırlama aracı aracın önünü farlardan bulur, başıboş rozet parçalarını atar | Bitti |
| Sadık müşteri aynı arabayla geri gelir | Bitti |
| `-arabaturu` test modu: her modeli sırayla kirli hâlde bölmeye alıp fotoğraflar | Bitti |
| Paket boyutu: arabalar 2K dokulu olduğu için zip 375 MB oldu; insan modelleriyle 402 MB. İstenirse dokular 1K'ya indirilip küçültülebilir. | Açık |
| Unity Asset Store'dan ek araba paketi | İsteğe bağlı: senin Unity hesabınla giriş gerekiyor |

## Aşama 3: Oynanış derinliği (bitti)

| İş | Durum |
|---|---|
| Leke türleri: kuş pisliği (ıslatıp yumuşat, kuruyken sürtme çizer), böcek kalıntısı (temizleyici + basınçlı su), ağaç reçinesi (yalnızca ıslak yüzeyde kil bar) | Bitti |
| Kil bar seti: 7. alet, geliştirmelerden alınır | Bitti |
| Hava durumu: güneşli / parçalı bulutlu / yağmurlu; müşteri sayısı, kuruma hızı, çamurlu araçlar, görünür yağmur, yarının tahmini | Bitti |
| İç ve Dış Yıkama hizmeti: kapı ve bagaj yanında E basılı tutarak süpürme ve silme | Bitti |
| Çırak: günlük ücretli, dokunmadığın bölmedeki aracı kendi yıkar ve teslim eder (ortalama 2-3 yıldız) | Bitti |
| Müşteri yorumları ve sadık müşteriler: memnun kalan geri gelir, daha sabırlıdır, bahşişi yüksektir | Bitti |

## Aşama 4: Ses ve his (bitti, gerçek kayıtlar hariç)

| İş | Durum |
|---|---|
| Sesler kodla üretiliyor: pompa motoru ve piston vuruşu, lans tıslaması, suyun çarpıp sıçraması, köpük kabarcıkları, ıslak eldiven ve havlu sürtmesi, kova çalkalama, panjur kapı, araç kapısı, kasa, süpürge, yağmur | Bitti |
| Konumlu ses: su çarptığı noktadan gelir; boyalı sacda parlak, betonda boğuk; yaklaştıkça sertleşir | Bitti |
| Bina içi yankı, içeride boğuk duyulan şehir sesi, floresan vızıltısı, kuşlar, uzaktan korna, çatıya vuran yağmur | Bitti |
| Ayak sesleri: kuru betonda tok, ıslak zeminde ve yağmurda şapırtılı | Bitti |
| Sıçrama ve çarpma sisi, zeminde gidere doğru akan su, ekrana sıçrayan damlalar (yağmurda yukarı bakınca da) | Bitti |
| Tabanca geri tepmesi, jet sürerken el titremesi, hafif kamera sarsıntısı; yüzeye çok yakınken lans gövdeye girmez | Bitti |
| Düzeltme: aşağı bakınca jet ve E etkileşimi oyuncunun kendi gövdesine çarpıyordu | Bitti |
| Gerçek ses kayıtları | Bekliyor: ücretsiz ve hesapsız indirilebilen (CC0) basınçlı yıkama kaydı bulunamadı. Freesound hesabınla ya da ücretli bir paketle eklenebilir. |

## Aşama 6: Karakter ve dükkân kimliği (bitti)

| İş | Durum |
|---|---|
| Yeni işletme ekranı: dükkân adı (ad önerisi ile), oyuncu adı, ten rengi, eldiven, iş kıyafeti; tabela ve kol önizlemesi | Bitti |
| Dükkân adı: cephe tabelası, direk tabela, reklam panosu, ofis bilgisayarı, ekranın sol üstü, gün sonu raporu, müşteri yorumları, kayıt yuvası. Uzun ad tabelaya sığacak kadar küçülür. | Bitti |
| Birinci şahısta el, bilek, reflektör şeritli kol seçilen renklerde; tabanca, lans ve sprey el görünecek kadar yukarı alındı | Bitti |
| Eski kayıtlar varsayılan kimlikle açılır | Bitti |
| `-kimliktest` test modu | Bitti |
| İnsan modelleri: Mixamo'dan 7 karakter (3 erkek, 3 kadın müşteri, çırak Remy) ve 5 animasyon (yürüme, bekleme, telefona bakma, oturma, lans tutma). "Köpük Garaj/İnsan Modellerini Hazırla" menüsü dokuları çıkarır, URP malzemesi kurar, boyu ayarlar, prefab ve animasyon denetleyicisi üretir. | Bitti |
| Müşteri: aracı bölmeye girince sürücü kapısından iner, bölmelerin arkasındaki koridordan ofise yürür, bekleme bankına oturur ya da ayakta telefonuna bakar. Teslimde kalkar, aynı yoldan aracına döner, biner; araç ondan sonra çıkar. | Bitti |
| Bekleme alanı: ofiste ahşap bank, "MÜŞTERİ BEKLEME" levhası, su sebili | Bitti |
| Çırak artık insan: araca yürür, çevresinde durak durak dolaşır. Püskürtürken lansı iki eliyle kaldırır, yürürken aşağı tutar. Eldiven, havlu, cila ve kil barla silerken eli aracın gerçek yüzeyine değer. Köpük beklerken ve boşta ofiste telefonuna bakar. | Bitti |
| `-insantest` test modu (iniş, bank, çırak, teslim; 11 ekran görüntüsü) | Bitti |

## Aşama 5: Yayın (bitti)

| İş | Durum |
|---|---|
| Ayarlar menüsü: grafik kalitesi (Düşük/Orta/Yüksek), çözünürlük, tam ekran, V-Sync, görüş açısı, fare hassasiyeti, fareyi ters çevirme, kamera sallanması, ana ses, ortam sesleri. Ana menüden ve Esc ile açılan duraklatma ekranından açılır. | Bitti |
| Üç kayıt yuvası: devam et, yeni işletme, sil. Oyun her teslimatta, siparişte ve gün sonunda kendiliğinden kaydeder. Eski sürümün tek kaydı 1. yuvaya taşınır. | Bitti |
| Duraklatma ekranı: devam, ayarlar, ana menüye dön, kaydet ve çık | Bitti |
| Windows sürümü: `Builds/KopukGaraj-1.0.0-Windows.zip` (arabalar ve insan modelleriyle 402 MB), exe simgesi | Bitti |
| Steam görselleri: 9 ekran görüntüsü (1920x1080), 4 kapsül, kütüphane kapsülü, başlığı, kahraman görseli ve saydam logo. Hepsi `SteamGorselleri/` klasöründe. | Bitti |
| Düzeltme: kir ve köpük katmanı bazen yanlış araçta çiziliyor ya da hiç görünmüyordu (URP SRP Batcher, araç dönüşümü malzeme tamponunun dışındaydı) | Bitti |
| Düzeltme: ana menüde elde alet görünüyordu | Bitti |
| Steam istemci simgesi (.ico) ve mağaza sayfası metni Steamworks'e senin hesabınla yüklenecek | Bekliyor |

## Oto yıkamacı gözüyle eksikler (Aralık 2026 oyun denemesinden sonra)

İlk elle denemede çıkan şikâyetler: sabahtan akşama aynı aracı köpükleyip yıkıyorsun, bir şey büyümüyor. İkinci şehir yok. Arka plan düz resim gibi ve avlunun sonu görünmez duvar. Kendi karakterin görünmüyor. Tabanca elinde her yere geliyor ve hortum yok.

Gerçek bir yıkamacının gününde olup oyunda olmayanlar:

- **Hortum ve alet düzeni:** tabanca makineye hortumla bağlıdır, iş bitince askıya asılır. Hortum yerde sürünür, bölmenin dışına yetmez. Kimse lansla ofise girmez.
- **Büyüme hissi:** işletmenin seviyesi, açılan yeni hizmetler, yeni müşteri tipleri, hedefler. Şu an ilk gün ile onuncu gün arasında fark az.
- **Araç büyüklüğü:** gerçekte SUV, pikap ve minibüs daha pahalıdır ve daha uzun sürer.
- **Toplu müşteri:** taksi durağı, kurye firması, galerici gibi sözleşmeler. Esnafın asıl düzenli geliri bunlardan gelir.
- **Uzun vadeli hedef:** dükkânın kredisi ya da kirası, şube açmak, zincir olmak.
- **Yer değiştirme:** başka şehirde şube. Her şehrin havası, kiri, müşterisi ve fiyatı farklı. İzmir'de tuz ve kum, Ankara'da kış ve yol tuzu, Antalya'da kiralık araç filoları.
- **Gerçek çevre:** sokağa çıkılabilen, gerçek binalı bir mahalle. Toptancıya gidip malzeme almak, gezici yıkama aracıyla müşterinin kapısına gitmek.
- **Kendi karakterin:** üçüncü şahıs kamera, aynada ya da gölgede kendini görmek, kıyafet seçimi.
- **Birlikte oynamak:** arkadaşınla aynı dükkânda biri köpüklerken öbürü kurular.
- **İş derinliği (sonraki aşamalar):** araç teslim alırken hasar kontrolü, aracı bölmeye kendin sürmek, ekipman arızası ve bakım, motor yıkama, koltuk yıkama, pasta cila makinesi, seramik kaplama, çay ocağı ve bekleme salonu, abonelik kartı.

## Yol haritası

| Aşama | İçerik | Durum |
|---|---|---|
| 7. Hortum ve alet düzeni | Tavandaki döner koldan inen gerçek hortum, tabanca askısı, tabanca bölmenin dışına çıkmaz, X ile aletleri bırakma, ofise girerken eller boşalır, çırağın lansı da hortuma bağlı, daha ayrıntılı tabanca ve köpük lansı, `-hortumtest` | Bitti |
| 8. İlerleme | İşletme seviyesi ve tecrübe puanı, seviyeyle açılan hizmet ve geliştirmeler, günlük hedefler ve ödülleri, araç büyüklüğüne göre fiyat, taksi durağı, kurye ve galeri sözleşmeleri, yönetim panelinde Kariyer sekmesi | Bitti (ilk parça) |
| 8b. İlerleme, ikinci parça | Dükkân kredisi ya da uzun vadeli borç hedefi, lüks araç müşterileri, yeni hizmetler (motor yıkama, koltuk yıkama, pasta cila), ekipman arızası ve bakım | Sırada |
| 9. Şehirler ve gerçek çevre | Şubeler: İstanbul'dan sonra İzmir ve Ankara; her şehrin kendi çevresi, havası, müşterisi, kirası. Düz cepheler yerine gerçek binalar, sokağa çıkış | Sırada |
| 10. Kendi karakterin | Yeni işletme ekranında beden seçimi, V ile üçüncü şahıs kamera, kıyafet renkleri karakterde | Sırada |
| 11. Çevrim içi | 2-4 kişilik ortak dükkân (biri kurar, diğerleri katılır). Ekonomi kurucuda tutulur, araçtaki kir değişimi fırça darbesi olarak gönderilir | İki parça bitti: aynı ağda adresle ve internetten davet koduyla (Unity Relay). Steam'e çıkınca Steam arkadaş daveti |

### Çevrim içi nasıl olur

**Seçilen yol: ortak dükkân.** İlk parça yapıldı (Aralık 2026):

- Unity Netcode for GameObjects 2.13 ile, yalnızca adlandırılmış iletiler ("KG" kanalı). Sahnedeki her şey kodla kurulduğu için ağ nesnesi (NetworkObject) kullanılmadı.
- **Kurucu yetkilidir:** müşteriler, kasa, saat, stok, hedefler ve kayıt kurucuda işler. Katılanlar istek gönderir (dükkânı aç, sipariş, geliştirme, fiyat, çırak, teslim, gün sonu, sözleşme, koli al ve rafa diz).
- **Yıkama:** aynı model, aynı kir dağılımı ve aynı tohumla kurulan araçların kir ızgarası birebir aynıdır. Her fırça darbesi ve her kuruma adımı sırayla herkese gönderilir, herkes aynı sonucu kendi hesaplar. Sonradan katılan, aracın sıkıştırılmış kir ızgarasını alır. Katılanın kendi darbesi beklemeden ekranına yansır.
- **Tabanca paylaşımı:** her bölmenin tek tabancası vardır. Biri tuttuğu sürece başkası alamaz; aynı anda alınırsa kurucu birine bırakır.
- Diğer ustalar tam gövdeyle görünür: yürür, çömelir, aletini taşır, hortumu döner koldan ona gelir, püskürttüğü su ve köpük görünür ve duyulur, başının üstünde adı yazar.
- Ortak oyunda Esc menüsü oyunu durdurmaz. Gün sonu raporu ve teslim sonucu herkese çıkar, "Yeni güne başla" bir kişinin basmasıyla herkes için geçer.
- **İnternet daveti (ikinci parça):** kurucu Unity Relay'den yer alır ve 6 haneli davet kodu üretir; katılan kodu yazar. Modem ayarı gerekmez, oyuncudan hesap istenmez (anonim giriş). Kod alınamazsa dükkân yerel ağa düşer. Ücretsiz katman ayda ortalama 50 eş zamanlı oyuncu. 8 Aralık 2026: proje Unity Cloud'daki "Köpük Garaj" projesine bağlandı; iki pencereli test gerçek davet koduyla (DJ86KL) Relay üzerinden hatasız geçti (bağlanma 4,5 sn).
- **Eksikler:** Steam'e çıkınca Steam arkadaş listesinden davet. Katılanın çırağı izlemesi yaklaşık, çırak kurucuda çalışır.

- **Ortak dükkân (önerilen):** bir oyuncu dükkânı açar, arkadaşları katılır. Para, itibar ve müşteriler ortaktır. Herkes kendi aletini kullanır. Unity Netcode ile önce aynı ağda ya da IP ile, sonra Steam üzerinden davetle.
- **Sıralama ve ziyaret:** herkes kendi dükkânında oynar; haftalık kazanç sıralaması ve arkadaşın dükkânını gezmek. Bunun için bir sunucu gerekir.
- **Neden erken karar:** çevrim içi sonradan eklenirse oyunun çoğu yeniden yazılır. Her yeni özellik bu işi büyütür.
