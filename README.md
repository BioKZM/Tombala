# Tombala

Yılbaşı gecesi arkadaşlarla oynayacak bir şey ararken "bari tombala yapalım" dedik, 24 saat sonra elimizde bu vardı. Steam üzerinden 8 kişiye kadar oynanıyor, masa dolmazsa boş sandalyelere Nermin Teyze ve Hayri Dayı gibi botlar oturuyor.

![Oyun ekranı](docs/oyun.jpg)

## İndir, oyna

[Releases](https://github.com/BioKZM/Tombala/releases) sayfasından son sürümün RAR dosyasını indirip bir klasöre çıkar ve `Tombala.exe`yi aç, gerçekten bu kadar. Kurulum falan yok, sadece Steam'in açık olsun.

Arkadaşlarınla oynamak için bir kişi "Masa kur" deyip masa kodunu gönderiyor, diğerleri de kodu kopyalayıp "Kodla otur" diyerek masaya geliyor. Kimseyi bulamadıysan "Botlarla oyna" ile teyzelerle dayılarla baş başa kalabilirsin. Oyunun kendi Steam sayfası olmadığı için Valve'in test kimliğini kullanıyoruz, o yüzden arkadaş listende Spacewar oynuyor görünürsen şaşırma.

## Kurallar

Her elin başında ortaya sekiz kağıt seriliyor ve herkes gözüne kestirdiğini kapmaya çalışıyor, yani kırmızıyı istiyorsan elini çabuk tutman lazım. Kağıtlar dağılınca bohçadan avuç avuç taş çıkmaya başlıyor, sende olan sayıyı görünce taşa ya da kartına basıp alıyorsun. Tur bitene kadar fark etmediğin taş bohçaya geri dönüyor ve bir daha ne zaman çıkacağı tamamen şansına kalıyor.

Bir satırı ilk dolduran 1, iki satırı ilk dolduran 2, tombalayı yapan da 4 puan alıyor, bütün ellerin sonunda en çok puanı toplayan kazanıyor. Heyecana gelip boşuna "TOMBALA" diye bağırırsan da bir süre köşende oturup yaptığını düşünüyorsun.

![Kağıt seçme](docs/kagit-secme.jpg)

## Evde rahat yok

Buraya kadarı bildiğin tombala, ama kalabalık bir evde oynadığın için kimse seni rahat bırakmıyor.

**Kedi:** Evin kedisi gelip tombala kağıdının üzerine yatıyor ve taş almana izin vermiyor. Kaldırmak için sevmen lazım ama dikkat et, huysuz bir kediyi çok sert seversen giderken taşlarından birini de düşürüp kaçar.

**Çay:** Birisi sağ olsun çayını tam kartının ortasına bırakıyor. Yavaşça kenara çekersen sorun yok, ama acele edip dökersen turun kalanını ıslanmış sayıları okumaya çalışarak geçiriyorsun.

**Dayı:** Taşları arada bir dayı çekiyor ve sayıyı düz söylemek ona yakışmadığı için "İstanbul'un plakası" ya da "7 kere 9" deyip senin bulmanı bekliyor.

**Elektrik:** Tam oyunun ortasında elektrik kesiliyor ve kartına imlecin ucundaki küçücük ışıkla bakmak zorunda kalıyorsun.

**Sallantı:** Biri masaya öyle bir vuruyor ki kartındaki taşların bir kısmı yere saçılıyor, hangisinin nereden düştüğünü hatırlayıp yerine koymak da sana kalıyor.

**Tebrikleşme:** Yılbaşı sonuçta, herkesin herkesi tek tek tebrik etmesi gerekiyor. Edenlere hediye kart var, oyuna dalıp birini unutanların da birkaç taşı gidiyor.

Bütün bunlar yetmezmiş gibi elinizdeki özel kartlarla birbirinize de bulaşabiliyorsunuz, mesela Silgi ile tombalasına bir taş kalmış arkadaşının taşını bohçaya geri yollayıp dostluğunuzu test edebilirsin. Ben sakin sakin tombala oynayacağım diyorsan da lobiden klasik oyunu seçmen yeterli.

| | |
|---|---|
| ![Kedi](docs/kedi.jpg) | ![Dayı](docs/dayi.jpg) |

## Kod tarafı

Oyunu masayı kuran kişinin bilgisayarı yönetiyor, diğer oyuncular sadece ne yapmak istediklerini gönderiyor ve sonucu ondan öğreniyor. Birinin bağlantısı koparsa yerine bot geçip onun kartıyla devam ediyor, geri döndüğünde de kaldığı yerden kartını devralıyor.

Kurcalamak istersen proje Unity 6000.3.9f1 ile açılıyor, oyun da `Assets/Scenes/Tombala.unity` sahnesinde. Kurallar `Scripts/Rules`, oda ve mesajlaşma `Scripts/Session`, Steam bağlantısı `Scripts/Steam`, UI Toolkit ile yapılan ekranlar da `Scripts/UI` klasöründe.

## Kullanılanlar

- [Facepunch.Steamworks](https://github.com/Facepunch/Facepunch.Steamworks) (MIT)
- Grandstander ve Mali fontları (OFL)
- Çoğu Kenney ve OpenGameArt'tan gelen CC0 sesler, tam listesi [SesKaynaklari.md](Assets/Scripts/Audio/SesKaynaklari.md) dosyasında
