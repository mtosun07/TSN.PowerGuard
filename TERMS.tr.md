Kullanım Koşulları
==================

TSN PowerGuard - 2.1.0 sürümünden itibaren geçerlidir.

Bu metin, TSN PowerGuard'ın ("Yazılım") hangi anlayışla sunulduğunu açıklar. LICENSE dosyasındaki MIT Lisansı ile birlikte okunur ve o lisansın tanıdığı hiçbir hakkı daraltmaz. Bu metinle LICENSE dosyası arasında bir çelişki olursa LICENSE dosyası geçerlidir.

1. Ücretsiz ve kamu yararına: Yazılımın bu sürümü kamu yararı gözetilerek ücretsiz sunulur.

2. Amaç: Yayımlamanın ana amacı hazır bir ürün dağıtmak değil; kaynak kodunu ve yöntemi paylaşmak, yaklaşımın uygulanabilir olduğunu göstermektir.

3. Emek ve haklar: Yazılımın mantığı, algoritmaları, mimarisi ve kaynak kodu geliştirici tarafından oluşturulmuştur. Bunlar üzerindeki haklar, hukukun tanıdığı ölçüde geliştiriciye aittir. Kullanma, kopyalama, değiştirme, dağıtma ve üzerine geliştirme izinleri MIT Lisansı'nda yazılı koşullarla verilmiştir.

4. Önce lisans: LICENSE dosyası ayrıca okunmalıdır. Bu metin açıklama ve uyarı ekler; lisansın yerini almaz.

5. Garanti ve sorumluluk yok: Yazılım "olduğu gibi", hiçbir garanti verilmeden sunulur. Yürürlükteki hukukun izin verdiği en geniş ölçüde, Yazılımın kullanılmasından veya kullanılamamasından doğan hiçbir zarar, kayıp veya talepten geliştirici sorumlu tutulamaz ve geliştiricinin bu konuda bir yükümlülüğü yoktur.

6. Açık kaynak, kullanmadan önce inceleme: Kaynak kodu herkese açıktır. Kullanıcı, Yazılıma güvenmeden önce kodu incelemeli veya incelettirmelidir.

7. Kendi durumunu bilme: Kullanıcı kendi donanımını, elektrik ve ağ düzenini, verilerini ve hukuki durumunu en iyi bilen kişidir; Yazılımı kullanıp kullanmamaya buna göre karar verir.

8. Bilinen riskler: Bunlarla sınırlı olmamak üzere:
   - Yazılım yanlış alarm verebilir veya gerçek bir kesintiyi kaçırabilir; örneğin izlenen bir cihaz UPS'e takılıysa, adresi değiştiyse ya da ağ düzeni değiştiyse.
   - Kapatma sırasında, kapanmayı engelleyen programlar varsayılan olarak zorla kapatılır; bu programlardaki kaydedilmemiş veriler kaybolur.
   - Girilen UPS süresi bir tahmindir; akü yaşlandıkça kısalır. Kapatma geç kalabilir.
   - Yazılım Windows'a, ağ cihazlarına ve bunların ayarlarına dayanır; güncellemeler veya ayar değişiklikleri davranışı etkileyebilir.
   - Yazılım; elektrik kesintisinin veya beklenmeyen bir kapanmanın yaralanmaya ya da ciddi zarara yol açabileceği sistemler (tıbbi cihaz, yaşam desteği, endüstriyel denetim gibi) için tasarlanmamıştır.

   Yazılıma güvenmeden önce deneme modu kullanılmalı ve UPS prizden çekilerek gerçek bir deneme yapılmalıdır.

9. Gizlilik: Yazılım kişisel veri toplamaz; geliştiriciye veya başka birine kişisel veri ya da kullanım bilgisi göndermez. Hesap, telemetri ve reklam yoktur; geliştiriciye ait bir sunucu yoktur. Ayarlar ve günlükler yalnızca bu bilgisayarda (%ProgramData%\TSN.PowerGuard) tutulur. Yazılımın kurduğu bağlantılar şunlardır:
   - Yerel ağ: seçilen cihazlara ping ve Wi-Fi taraması. Cihaz adı aranırken cihazların kendisine (mDNS, UPnP) ve modeme ad sorusu gönderilir. Modemin bu soruyu kendi DNS sunucusuna iletmesi Yazılımın denetiminde değildir.
   - İnternet denetimi: açıksa 1.1.1.1, 8.8.8.8 ve 9.9.9.9 adreslerine ping (Ayarlar'dan değiştirilebilir). Bu istekler kullanıcı verisi taşımaz; karşı taraf yalnızca bağlantının genel IP adresini görür.
   - Güncelleme: yalnızca "Güncellemeleri denetle" düğmesine basılınca GitHub'a istek gönderilir; istekte program adı ve sürümü bulunur. Bu istek için GitHub'ın kendi gizlilik koşulları geçerlidir.

10. Önceki sürümler: 1.0.0 ve 2.0.0 sürümleri bu metin olmadan, MIT Lisansı ile yayımlanmıştır; o sürümler için lisanstaki garanti ve sorumluluk reddi geçerlidir. Bu metin, o sürümlerin kullanıcıları da okuyabilsin diye burada yayımlanır.

11. Değişiklikler: Bu metin depoda güncellenebilir. Yeni metin, ondan sonra yayımlanan sürümler için geçerlidir; her sürümle birlikte gelen metin o sürüm için geçerlidir.

12. Bölünebilirlik: Bir maddenin geçersiz sayılması diğer maddeleri etkilemez.

Soru ve sorun bildirimi: https://github.com/mtosun07/TSN.PowerGuard/issues

English version: TERMS.md
