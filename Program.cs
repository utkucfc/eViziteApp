using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using ClosedXML.Excel;
using eViziteApp.Services;
using sgkEvizite;

namespace eViziteApp
{
    class Program
    {
        public static string ROOTDIR = @"C:\RPA_SURECLER";
        public static string anaKlasor = Path.Combine(ROOTDIR, "eVizite");
        public static string excelYolu = Path.Combine(ROOTDIR, "sgkExcel.xlsx");
        static int _tamamlananFirmaSayisi = 0;
        static readonly object logLock = new();
        static readonly ConcurrentDictionary<string, SemaphoreSlim> firmaSemaphores = new();

        static async Task Main(string[] args)
        {
            await Updater.CheckAndUpdateAsync(new UpdateOptions
            {
                ChannelUrl = "https://github.com/<org>/<repo>/releases/download/v1.0.0/version.json",
                LaunchExeName = "eViziteApp.exe",
                UpdaterExeName = "UpdateTool.exe", // yeni updater exe
                TempFolderName = "eViziteApp_Update"
            });

            DataModel dm = new();

            var excel = new ExcelOperasyonlari(excelYolu);
            var firmalar = excel.FirmalariOku();
            var mailService = new MailService();
            mailService.GonderBaslangicMail(firmalar.Count);
            var tokenService = new TokenService();

            int maxParallel = Environment.ProcessorCount;
            int ioLimit = HesaplaMaxIOParalellik();

            using var semaphore = new SemaphoreSlim(maxParallel);
            using var ioSemaphore = new SemaphoreSlim(ioLimit);

            var tasks = firmalar.Select(async firma =>
            {
                dm.KontrolEdilenFirmaSayisi++;
                await semaphore.WaitAsync();
                using var firmaWorkbook = new XLWorkbook();
                try
                {
                    if (!firma.IsGormezlikOnay)
                    {
                        firma.Durum = "İş Görmezlik Değeri = 0 -> İşlem Yapılmayacak.";
                        return;
                    }

                    var client = ConfiguredViziteClient();
                    var token = await tokenService.GetTokenAsync(firma, client);
                    if (string.IsNullOrEmpty(token)) return;

                    var raporService = new RaporService(client, firma.KullaniciKodu, firma.IsyeriKodu, token);
                    var mahsuplasmaService = new MahsuplastirmaService(client, firma.KullaniciKodu, firma.IsyeriKodu, token);

                    var bugun = DateTime.Today.ToString("dd.MM.yyyy");
                    var buAyinIlkGunu = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).ToString("dd.MM.yyyy");
                    var buAyinSonGunu = new DateTime(DateTime.Today.Year, DateTime.Today.Month, DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month)).ToString("dd.MM.yyyy");
                    var oncekiAyinIlkGunu = new DateTime(DateTime.Today.Year, DateTime.Today.Month - 1, 1);
                    var oncekiAyinSonGunu = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddDays(-1).ToString("dd.MM.yyyy");
                    var firmaKey = $"{firma.KullaniciKodu}-{firma.IsyeriKodu}";
                    var firmaSem = firmaSemaphores.GetOrAdd(firmaKey, _ => new SemaphoreSlim(1, 1));




                    bool raporVar = false, mahsupVar = false, onayliRaporVar = false, hataVar = false;



                    // Rapor Arama ve Onay Döngüsü
                    int raporAramaSatir = 2;

                    var raporSheet = firmaWorkbook.AddWorksheet("Raporlar");
                    raporSheet.Cell(1, 1).Value = "Firma Adı";
                    raporSheet.Cell(1, 2).Value = "Şube Adı";
                    raporSheet.Cell(1, 3).Value = "Kullanıcı Kodu";
                    raporSheet.Cell(1, 4).Value = "TCKN";
                    raporSheet.Cell(1, 5).Value = "Ad Soyad";
                    raporSheet.Cell(1, 6).Value = "Vaka";
                    raporSheet.Cell(1, 7).Value = "Rapor ID";
                    raporSheet.Cell(1, 8).Value = "Ayakta Rapor Başlangıç Tarihi";
                    raporSheet.Cell(1, 9).Value = "Ayakta Rapor Bitiş Tarihi";
                    raporSheet.Cell(1, 10).Value = "İş Başı Kontrol Tarihi";
                    raporSheet.Cell(1, 11).Value = "İş Kazası Tarihi (varsa)";
                    raporSheet.Cell(1, 12).Value = "Poliklinik Tarihi";
                    raporSheet.Cell(1, 13).Value = "Rapor Durumu";
                    raporSheet.Cell(1, 14).Value = "Rapor Sıra No";
                    raporSheet.Cell(1, 15).Value = "Rapor Takip No";
                    raporSheet.Cell(1, 16).Value = "Tesis Adı";
                    raporSheet.Cell(1, 17).Value = "Tesis Kodu";
                    raporSheet.Cell(1, 18).Value = "Yatarak Rapor Başlangıç Tarihi";
                    raporSheet.Cell(1, 19).Value = "Yatarak Rapor Bitiş Tarihi";
                    raporSheet.Cell(1, 20).Value = "Doğum Öncesi Rapor Başlangıç Tarihi";
                    raporSheet.Cell(1, 21).Value = "Arşiv";
                    raporSheet.Cell(1, 22).Value = "Onay Durumu";

                    while (true)
                    {
                        var cevapRapor = raporService.RaporAraTarihle(bugun);

                        Console.WriteLine(cevapRapor.sonucAciklama);
                        var raporlar = cevapRapor?.raporAramaTarihleBeanArray;
                        Console.WriteLine($"Firma: {firma.Sgkisyeri}, Firma Kodu: {firma.KullaniciKodu}-{firma.IsyeriKodu}, Bulunan Rapor Sayısı: {raporlar?.Length}");
                        if (raporlar == null || raporlar.Length == 0)
                        {
                            firma.Durum = cevapRapor.sonucAciklama ?? "Web serviste hata oluştu, cevap alınamadı.";
                            hataVar = true;
                            break;
                        }
                        foreach (var rapor in raporlar)
                        {
                            dm.KontrolEdilenRaporSayisi++;

                            //ABITTAR = ayakta bitiş tarihi, YATRAPBITTAR yatarak bitiş tarihi
                            //sonra rapor bitiş tarihini belirle. Kural: ABITTAR 01.01.0001 ise YATRAPBITTAR = rapor bitiş tarihi olacak
                            rapor.ABASTAR = TarihFormatla(rapor.ABASTAR);
                            rapor.ABITTAR = TarihFormatla(rapor.ABITTAR);
                            rapor.YATRAPBASTAR = TarihFormatla(rapor.YATRAPBASTAR);
                            rapor.YATRAPBITTAR = TarihFormatla(rapor.YATRAPBITTAR);
                            rapor.ISBASKONTTAR = TarihFormatla(rapor.ISBASKONTTAR);
                            rapor.ISKAZASITARIHI = TarihFormatla(rapor.ISKAZASITARIHI);
                            rapor.POLIKLINIKTAR = TarihFormatla(rapor.POLIKLINIKTAR);

                            string raporBaslangicTarihi = (rapor.ABASTAR == "01.01.0001") ? rapor.YATRAPBASTAR : rapor.ABASTAR;
                            string raporBitisTarihi = (rapor.ABITTAR == "01.01.0001") ? rapor.YATRAPBITTAR : rapor.ABITTAR;


                            raporSheet.Cell(raporAramaSatir, 1).Value = firma.FirmaAdi;
                            raporSheet.Cell(raporAramaSatir, 2).Value = firma.Sgkisyeri;
                            raporSheet.Cell(raporAramaSatir, 3).Value = firma.KullaniciKodu + "-" + firma.IsyeriKodu;
                            raporSheet.Cell(raporAramaSatir, 4).Value = rapor.TCKIMLIKNO;
                            raporSheet.Cell(raporAramaSatir, 5).Value = $"{rapor.AD.Trim()} {rapor.SOYAD.Trim()}";
                            raporSheet.Cell(raporAramaSatir, 6).Value = $"{rapor.VAKAADI} ({rapor.VAKA})";
                            raporSheet.Cell(raporAramaSatir, 7).Value = rapor.MEDULARAPORID;
                            raporSheet.Cell(raporAramaSatir, 8).Value = rapor.ABASTAR;
                            raporSheet.Cell(raporAramaSatir, 9).Value = rapor.ABITTAR;
                            raporSheet.Cell(raporAramaSatir, 10).Value = rapor.ISBASKONTTAR;
                            raporSheet.Cell(raporAramaSatir, 11).Value = rapor.ISKAZASITARIHI;
                            raporSheet.Cell(raporAramaSatir, 12).Value = rapor.POLIKLINIKTAR;
                            raporSheet.Cell(raporAramaSatir, 13).Value = rapor.RAPORDURUMU;
                            raporSheet.Cell(raporAramaSatir, 14).Value = rapor.RAPORSIRANO;
                            raporSheet.Cell(raporAramaSatir, 15).Value = rapor.RAPORTAKIPNO;
                            raporSheet.Cell(raporAramaSatir, 16).Value = rapor.TESISADI;
                            raporSheet.Cell(raporAramaSatir, 17).Value = rapor.TESISKODU;
                            raporSheet.Cell(raporAramaSatir, 18).Value = rapor.YATRAPBASTAR;
                            raporSheet.Cell(raporAramaSatir, 19).Value = rapor.YATRAPBITTAR;
                            raporSheet.Cell(raporAramaSatir, 20).Value = rapor.DOGUMONCBASTAR;
                            raporSheet.Cell(raporAramaSatir, 21).Value = rapor.ARSIV;
                            string onayDurumu = "";
                            try
                            {
                                var onay = raporService.RaporOnayla(
                                    rapor.TCKIMLIKNO,
                                    rapor.VAKA,
                                    rapor.MEDULARAPORID,
                                    "0",
                                    raporBitisTarihi);

                                onayDurumu = onay.raporOnayReturn?.sonucAciklama ?? "Boş yanıt";
                                if (onayDurumu.ToLower().Contains("rapor başarı ile"))
                                {
                                    dm.OnaylananRaporSayisi++;
                                }
                            }
                            catch (Exception ex)
                            {
                                onayDurumu = "Onaylanamadı. Manuel kontrol et: " + ex.Message;
                            }
                            raporSheet.Cell(raporAramaSatir, 22).Value = onayDurumu;
                            raporAramaSatir++;
                        }

                        raporVar = true;

                        if (raporlar.Length < 100)
                            break;
                    }

                    if (firma.Mahsuplasma)
                    {
                        MakbuzRaporBean[] mahsuplar;
                        await firmaSem.WaitAsync();
                        try
                        {
                            var bitisTarihi = DateTime.Today;
                            var baslangicTarihi = bitisTarihi.AddDays(-30);

                            mahsuplar = await Task.Run(() =>
                                mahsuplasmaService.MahsuplastirmaTarihleListele(
                                    baslangicTarihi.ToString("dd.MM.yyyy"),
                                    bitisTarihi.ToString("dd.MM.yyyy")));
                        }
                        finally { firmaSem.Release(); }

                        if (mahsuplar?.Length > 0)
                        {
                            var sheet = firmaWorkbook.AddWorksheet("Mahsuplaşmalar");
                            sheet.Cell(1, 1).Value = "TCKN";
                            sheet.Cell(1, 2).Value = "Ad Soyad";
                            sheet.Cell(1, 3).Value = "Vaka";
                            sheet.Cell(1, 4).Value = "Ödeme Başlangıç Tarihi";
                            sheet.Cell(1, 5).Value = "Ödeme Bitiş Tarihi";
                            sheet.Cell(1, 6).Value = "Tutar";
                            sheet.Cell(1, 7).Value = "Durum";

                            int row = 2;
                            foreach (var m in mahsuplar)
                            {
                                dm.KontrolEdilenMahsuplasmaSayisi++;

                                sheet.Cell(row, 1).Value = m.tcKimlikNo;
                                sheet.Cell(row, 2).Value = m.adiSoyadi;
                                sheet.Cell(row, 3).Value = m.vakaAdi;
                                sheet.Cell(row, 4).Value = m.odemeBasTar;
                                sheet.Cell(row, 5).Value = m.odemeBitTar;
                                sheet.Cell(row, 6).Value = m.odenenTutar;
                                string durum = "";
                                try
                                {
                                    var resp = mahsuplasmaService.MahsuplaOnayla(
                                        m.tcKimlikNo, m.vakaAdi, m.id,
                                        m.odemeBasTar, m.odemeBitTar,
                                        m.odenenTutar.ToString());
                                    durum = resp.mahsuplastirmaOnayReturn.sonucAciklama ?? "Boş yanıt";
                                    if (durum.ToLower().Contains("başarılı"))
                                    {
                                        dm.OnaylananMahsuplasmaSayisi++;
                                    }
                                }
                                catch (Exception ex)
                                {
                                    durum = "Mahsuplaştırılamadı. Manuel kontrol et: " + ex.Message;
                                }
                                sheet.Cell(row, 7).Value = durum;
                                row++;
                            }
                            mahsupVar = true;
                        }
                    }

                    OnayliRaporlarTarihleBean[] onayliRaporlar;
                    onayliRaporlar = await Task.Run(() => raporService.onayliRaporlarTarihleResponse(oncekiAyinIlkGunu.ToString("dd.MM.yyyy"), bugun).onayliRaporlarTarihileReturn.onayliRaporlarTarihleBeanArray);
                    if (onayliRaporlar?.Length > 0)
                    {
                        var onayliRaporSheet = firmaWorkbook.AddWorksheet("Onayli Raporlar");
                        onayliRaporSheet.Cell(1, 1).Value = "TCKN";
                        onayliRaporSheet.Cell(1, 2).Value = "Ad Soyad";
                        onayliRaporSheet.Cell(1, 3).Value = "Vaka";
                        onayliRaporSheet.Cell(1, 4).Value = "Rapor Takip No";
                        onayliRaporSheet.Cell(1, 5).Value = "Rapor Sıra No";
                        onayliRaporSheet.Cell(1, 6).Value = "Poliklinik Tarihi";
                        onayliRaporSheet.Cell(1, 7).Value = "İş Baş. Kont. Tarihi";
                        onayliRaporSheet.Cell(1, 8).Value = "İş Kazası Tarihi (varsa)";
                        onayliRaporSheet.Cell(1, 9).Value = "Rapor ID";

                        int satir = 2;
                        foreach (var onayliRapor in onayliRaporlar)
                        {
                            onayliRapor.POLIKLINIKTAR = TarihFormatla(onayliRapor.POLIKLINIKTAR);
                            onayliRapor.ISBASKONTTAR = TarihFormatla(onayliRapor.ISBASKONTTAR);
                            onayliRapor.ISKAZASITARIHI = TarihFormatla(onayliRapor.ISKAZASITARIHI);

                            onayliRaporSheet.Cell(satir, 1).Value = onayliRapor.TCKIMLIKNO;
                            onayliRaporSheet.Cell(satir, 2).Value = $"{onayliRapor.AD?.Trim()} {onayliRapor.SOYAD}";
                            onayliRaporSheet.Cell(satir, 3).Value = $"{onayliRapor.VAKAADI} ({onayliRapor.VAKA})";
                            onayliRaporSheet.Cell(satir, 4).Value = onayliRapor.RAPORTAKIPNO;
                            onayliRaporSheet.Cell(satir, 5).Value = onayliRapor.RAPORSIRANO;
                            onayliRaporSheet.Cell(satir, 6).Value = onayliRapor.POLIKLINIKTAR;
                            onayliRaporSheet.Cell(satir, 7).Value = onayliRapor.ISBASKONTTAR;
                            onayliRaporSheet.Cell(satir, 8).Value = onayliRapor.ISKAZASITARIHI;
                            onayliRaporSheet.Cell(satir, 9).Value = onayliRapor.MEDULARAPORID;
                            satir++;
                            dm.OnayliRaporKaydetmeSayisi++;
                        }
                        onayliRaporVar = true;
                    }

                    //TarihSorguBean[] arsivRaporlar;
                    //arsivRaporlar = await Task.Run(() => raporService.tarihSorguBeans(oncekiAyinIlkGunu.ToString("dd.MM.yyyy"), bugun));
                    //if (arsivRaporlar?.Length > 0)
                    //{
                    //    var arsivSheet = firmaWorkbook.AddWorksheet("Arşiv Raporlar");
                    //    arsivSheet.Cell(1, 1).Value = "TCKN";
                    //    arsivSheet.Cell(1, 2).Value = "Ad Soyad";
                    //    arsivSheet.Cell(1, 3).Value = "Vaka";
                    //    arsivSheet.Cell(1, 4).Value = "Rapor Takip No";
                    //    arsivSheet.Cell(1, 5).Value = "Rapor Sıra No";
                    //    arsivSheet.Cell(1, 6).Value = "Poliklinik Tarihi";
                    //    arsivSheet.Cell(1, 7).Value = "İş Baş. Kont. Tarihi";

                    //    int satir = 2;
                    //    foreach (var rapor in arsivRaporlar)
                    //    {
                    //        string onay = "";
                    //        try
                    //        {
                    //            Console.WriteLine($"{rapor.SIGORTALIADSOYAD}, {rapor.TCKIMLIKNO}, {rapor.VAKAADI}");
                    //            //var resp = raporService.RaporOnayla(
                    //            //    rapor.TCKIMLIKNO,
                    //            //    rapor.VAKA,
                    //            //    rapor.MEDULARAPORID,
                    //            //    "0",
                    //            //    rapor.ABITTAR);
                    //            //onay = resp.raporOnayReturn?.sonucAciklama ?? "Boş yanıt";
                    //        }
                    //        catch (Exception ex)
                    //        {
                    //            onay = "Onaylanamadı. Manuel kontrol et: " + ex.Message;
                    //        }
                    //        arsivSheet.Cell(satir, 5).Value = onay;
                    //        satir++;
                    //    }
                    //    arsivVar = true;
                    //}

                    if (raporVar || mahsupVar || onayliRaporVar)
                    {
                        var tarihliKlasor = Path.Combine(anaKlasor, "FirmaRaporlari", DateTime.Today.ToString("dd.MM.yyyy"));
                        Directory.CreateDirectory(tarihliKlasor);
                        var firmaKlasoru = Path.Combine(tarihliKlasor, $"{firma.KullaniciKodu}-{firma.IsyeriKodu}");
                        Directory.CreateDirectory(firmaKlasoru);
                        var dosyaAdi = $"{firma.FirmaAdi}_{firma.Sgkisyeri}_{firma.KullaniciKodu}-{firma.IsyeriKodu}_{DateTime.Now:HHmmss}.xlsx";
                        var dosyaYolu = Path.Combine(firmaKlasoru, dosyaAdi);

                        firmaWorkbook.SaveAs(dosyaYolu);
                        mailService.GonderFirmaTamamlandiMail(firma, firmaKlasoru, tarihliKlasor);
                        _tamamlananFirmaSayisi++;
                        dm.IslemYapilanFirmaSayisi++;
                        firma.Durum = "İşlem tamamlandı.";
                    }
                    else
                    {
                        if (!hataVar)
                        {
                            firma.Durum = "Onaylanacak rapor yok.";
                        }
                    }
                }

                catch (Exception ex)
                {
                    firma.Durum = "Hata! Yapılan işlemler kaydedildi. Lütfen manuel kontrol ediniz. [Log: " + ex.Message + "]";
                    try
                    {
                        var tarihliKlasor = Path.Combine(anaKlasor, "FirmaRaporlari", DateTime.Today.ToString("dd.MM.yyyy"));
                        Directory.CreateDirectory(tarihliKlasor);
                        var firmaKlasoru = Path.Combine(tarihliKlasor, $"{firma.KullaniciKodu}-{firma.IsyeriKodu}");
                        Directory.CreateDirectory(firmaKlasoru);
                        var dosyaAdi = $"{firma.FirmaAdi}_{firma.Sgkisyeri}_{firma.KullaniciKodu}-{firma.IsyeriKodu}_{DateTime.Now:HHmmss}.xlsx";
                        var dosyaYolu = Path.Combine(firmaKlasoru, dosyaAdi);
                        firmaWorkbook.SaveAs(dosyaYolu);
                        mailService.GonderFirmaTamamlandiMail(firma, firmaKlasoru, tarihliKlasor);
                        _tamamlananFirmaSayisi++;
                        dm.IslemYapilanFirmaSayisi++;
                    }
                    catch (Exception)
                    {
                        firma.Durum = "Hata: Excel Kaydedilemedi. [Log: " + ex.Message + "]";
                        throw;
                    }

                    LogHata(firma, ex.ToString());
                }
                finally
                {
                    semaphore.Release();
                    Console.WriteLine($"[{firma.KullaniciKodu}-{firma.IsyeriKodu}] => {firma.Durum}");
                    //16 dakika bekle
                    Thread.Sleep(16 * 60 * 1000);
                }
            });

            await Task.WhenAll(tasks);

            using var workbook = new XLWorkbook(excelYolu);
            var ws = workbook.Worksheet(1);
            excel.DurumlariYaz(firmalar, workbook, ws);
            workbook.Save();
            Console.WriteLine("Tüm işlemler tamamlandı.");
            Thread.Sleep(2000);
            mailService.GonderBitisMail(firmalar.Count, _tamamlananFirmaSayisi, excelYolu);
            DataAnalyseService.KaydetDataModel(dm);
            Console.ReadKey();
        }

        static ViziteGonderClient ConfiguredViziteClient()
        {
            var binding = new System.ServiceModel.BasicHttpsBinding
            {
                MaxReceivedMessageSize = 1234567890,
                SendTimeout = TimeSpan.FromSeconds(30),
                OpenTimeout = TimeSpan.FromSeconds(30),
                ReceiveTimeout = TimeSpan.FromMinutes(5)
            };

            var endpoint = new System.ServiceModel.EndpointAddress("https://uyg.sgk.gov.tr/Ws_Vizite/services/ViziteGonder");
            var client = new ViziteGonderClient(binding, endpoint);

            // Davranışı ekle
            client.Endpoint.EndpointBehaviors.Add(new LoggingBehavior());

            return client;
        }

        static int HesaplaMaxIOParalellik()
        {
            int cpu = Environment.ProcessorCount;
            int ioParalellik = Math.Clamp(cpu / 2, 1, 6);
            Console.WriteLine($"IO işlemleri için maksimum paralellik: {ioParalellik}");
            return ioParalellik;
        }

        static void LogHata(FirmaModel firma, string hata)
        {
            try
            {
                string logDir = Path.Combine(anaKlasor, "Loglar");
                Directory.CreateDirectory(logDir);

                string logPath = Path.Combine(logDir, "hatalar_log.txt");
                string logSatiri = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {firma.FirmaAdi} ({firma.KullaniciKodu}-{firma.IsyeriKodu}): {hata}";

                lock (logLock)
                {
                    File.AppendAllLines(logPath, new[] { logSatiri });
                }
            }
            catch { }
        }
        static string TarihFormatla(string formatlanacakTarih)
        {
            string formatlanmisTarih = formatlanacakTarih;
            if (!string.IsNullOrWhiteSpace(formatlanmisTarih))
            {
                var tarihListesi = formatlanmisTarih.Split('-');
                if (tarihListesi.Length == 3)
                {
                    formatlanmisTarih = $"{tarihListesi[2]}.{tarihListesi[1]}.{tarihListesi[0]}";
                }
            }
            else
            {
                formatlanmisTarih = "";
            }
            return formatlanmisTarih;
        }
    }
}
