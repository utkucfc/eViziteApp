//using System;
//using System.IO;
//using System.Linq;
//using System.Threading;
//using System.Threading.Tasks;
//using System.Collections.Concurrent;
//using ClosedXML.Excel;
//using eViziteApp.Services;
//using sgkEvizite;

//namespace eViziteApp
//{
//    class Program
//    {
//        public static string ROOTDIR = @"C:\RPA_SURECLER";
//        public static string anaKlasor = Path.Combine(ROOTDIR, "eVizite");
//        public static string excelYolu = Path.Combine(ROOTDIR, "sgkExcel.xlsx");
//        static int _tamamlananFirmaSayisi = 0;
//        static readonly object logLock = new();
//        static readonly ConcurrentDictionary<string, SemaphoreSlim> firmaSemaphores = new();

//        static int HesaplaMaxIOParalellik()
//        {
//            int cpu = Environment.ProcessorCount;
//            int ioParalellik = Math.Clamp(cpu / 2, 1, 6);
//            Console.WriteLine($"IO işlemleri için maksimum paralellik: {ioParalellik}");
//            return ioParalellik;
//        }

//        static void LogHata(FirmaModel firma, string hata)
//        {
//            try
//            {
//                string logDir = Path.Combine(anaKlasor, "Loglar");
//                Directory.CreateDirectory(logDir);

//                string logPath = Path.Combine(logDir, "hatalar_log.txt");
//                string logSatiri = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {firma.FirmaAdi} ({firma.KullaniciKodu}-{firma.IsyeriKodu}): {hata}";

//                lock (logLock)
//                {
//                    File.AppendAllLines(logPath, new[] { logSatiri });
//                }
//            }
//            catch { }
//        }

//        static async Task Main(string[] args)
//        {
//            var excel = new ExcelOperasyonlari(excelYolu);
//            var firmalar = excel.FirmalariOku();
//            var mailService = new MailService();
//            mailService.GonderBaslangicMail(firmalar.Count);
//            var tokenService = new TokenService();

//            int maxParallel = Environment.ProcessorCount;
//            int ioLimit = HesaplaMaxIOParalellik();

//            using var semaphore = new SemaphoreSlim(maxParallel);
//            using var ioSemaphore = new SemaphoreSlim(ioLimit);

//            var tasks = firmalar.Select(async firma =>
//            {
//                await semaphore.WaitAsync();
//                try
//                {
//                    if (!firma.IsGormezlikOnay)
//                    {
//                        firma.Durum = "İş Görmezlik Değeri = 0";
//                        return;
//                    }

//                    var client = ConfiguredViziteClient();
//                    var token = await tokenService.GetTokenAsync(firma, client);
//                    if (string.IsNullOrEmpty(token)) return;

//                    var raporService = new RaporService(client, firma.KullaniciKodu, firma.IsyeriKodu, token);
//                    var mahsuplasmaService = new MahsuplastirmaService(client, firma.KullaniciKodu, firma.IsyeriKodu, token);

//                    var bugun = DateTime.Today.ToString("dd.MM.yyyy");
//                    var buAyinIlkGunu = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).ToString("dd.MM.yyyy");
//                    var buAyinSonGunu = new DateTime(DateTime.Today.Year, DateTime.Today.Month, DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month)).ToString("dd.MM.yyyy");
//                    var oncekiAyinIlkGunu = new DateTime(DateTime.Today.Year, DateTime.Today.Month - 1, 1).ToString("dd.MM.yyyy");
//                    var oncekiAyinSonGunu = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddDays(-1).ToString("dd.MM.yyyy");
//                    Console.WriteLine(oncekiAyinIlkGunu + "-" + bugun);
//                    var firmaKey = $"{firma.KullaniciKodu}-{firma.IsyeriKodu}";
//                    var firmaSem = firmaSemaphores.GetOrAdd(firmaKey, _ => new SemaphoreSlim(1, 1));




//                    bool raporVar = false, mahsupVar = false, onayliRaporVar = false, arsivVar = false;

//                    using var firmaWorkbook = new XLWorkbook();

//                    RaporAramaTarihleBean[] raporlar;
//                    await firmaSem.WaitAsync();
//                    try
//                    {
//                        raporlar = await Task.Run(() => raporService.RaporAraTarihle(bugun));
//                    }
//                    finally
//                    {
//                        firmaSem.Release();
//                    }
//                    if (raporlar?.Length > 0)
//                        Console.WriteLine(raporlar.Count());
//                    {
//                        var raporSheet = firmaWorkbook.AddWorksheet("Raporlar");
//                        raporSheet.Cell(1, 1).Value = "TCKN";
//                        raporSheet.Cell(1, 2).Value = "Ad";
//                        raporSheet.Cell(1, 3).Value = "Vaka";
//                        raporSheet.Cell(1, 4).Value = "Medula Rapor ID";
//                        raporSheet.Cell(1, 5).Value = "Bitiş Tarihi";
//                        raporSheet.Cell(1, 6).Value = "Onay Durumu";

//                        int satir = 2;
//                        foreach (var rapor in raporlar)
//                        {
//                            var ABITTARihiList = rapor.ABITTAR.Split('-');
//                            if (ABITTARihiList.Length == 3)
//                            {
//                                rapor.ABITTAR = $"{ABITTARihiList[2]}.{ABITTARihiList[1]}.{ABITTARihiList[0]}"; // Gün-Ay-Yıl formatına çevir
//                            }

//                            raporSheet.Cell(satir, 1).Value = rapor.TCKIMLIKNO;
//                            raporSheet.Cell(satir, 2).Value = $"{rapor.AD.Trim()} ({rapor.SOYAD.Trim()})";
//                            raporSheet.Cell(satir, 3).Value = $"{rapor.VAKAADI} ({rapor.VAKA})";
//                            raporSheet.Cell(satir, 4).Value = rapor.MEDULARAPORID;
//                            raporSheet.Cell(satir, 5).Value = rapor.ABITTAR;
//                            string onay = "";
//                            try
//                            {
//                                var resp = raporService.RaporOnayla(
//                                    rapor.TCKIMLIKNO,
//                                    rapor.VAKA,
//                                    rapor.MEDULARAPORID,
//                                    "0",
//                                    rapor.ABITTAR);
//                                onay = resp.raporOnayReturn?.sonucAciklama ?? "Boş yanıt";
//                                //onay = $"Onaylandı-test"; // Simüle edilmiş onay durumu
//                            }
//                            catch (Exception ex)
//                            {
//                                onay = "Onaylanamadı. Manuel kontrol et: " + ex.Message;
//                            }
//                            raporSheet.Cell(satir, 6).Value = onay;
//                            satir++;
//                        }

//                        raporVar = true;
//                    }


//                    if (firma.Mahsuplasma)
//                    {
//                        MakbuzRaporBean[] mahsuplar;
//                        await firmaSem.WaitAsync();
//                        try
//                        {
//                            var bitisTarihi = DateTime.Today;
//                            var baslangicTarihi = bitisTarihi.AddDays(-30);

//                            mahsuplar = await Task.Run(() =>
//                                mahsuplasmaService.MahsuplastirmaTarihleListele(
//                                    baslangicTarihi.ToString("dd.MM.yyyy"),
//                                    bitisTarihi.ToString("dd.MM.yyyy")));
//                        }
//                        finally { firmaSem.Release(); }

//                        if (mahsuplar?.Length > 0)
//                        {
//                            var sheet = firmaWorkbook.AddWorksheet("Mahsuplaşmalar");
//                            sheet.Cell(1, 1).Value = "TCKN";
//                            sheet.Cell(1, 2).Value = "Ad Soyad";
//                            sheet.Cell(1, 3).Value = "Vaka";
//                            sheet.Cell(1, 4).Value = "Başlangıç";
//                            sheet.Cell(1, 5).Value = "Bitiş";
//                            sheet.Cell(1, 6).Value = "Tutar";
//                            sheet.Cell(1, 7).Value = "Durum";

//                            int row = 2;
//                            foreach (var m in mahsuplar)
//                            {
//                                sheet.Cell(row, 1).Value = m.tcKimlikNo;
//                                sheet.Cell(row, 2).Value = m.adiSoyadi;
//                                sheet.Cell(row, 3).Value = m.vakaAdi;
//                                sheet.Cell(row, 4).Value = m.odemeBasTar;
//                                sheet.Cell(row, 5).Value = m.odemeBitTar;
//                                sheet.Cell(row, 6).Value = m.odenenTutar;
//                                string durum = "";
//                                try
//                                {
//                                    var resp = mahsuplasmaService.MahsuplaOnayla(
//                                        m.tcKimlikNo, m.vakaAdi, m.id,
//                                        m.odemeBasTar, m.odemeBitTar,
//                                        m.odenenTutar.ToString());
//                                    durum = resp.mahsuplastirmaOnayReturn.sonucAciklama ?? "Boş yanıt";
//                                }
//                                catch (Exception ex)
//                                {
//                                    durum = "Mahsuplaştırılamadı. Manuel kontrol et: " + ex.Message;
//                                }
//                                sheet.Cell(row, 7).Value = durum;
//                                row++;
//                            }
//                            mahsupVar = true;
//                        }
//                    }

//                    OnayliRaporlarTarihleBean[] onayliRaporlar;
//                    onayliRaporlar = await Task.Run(() => raporService.onayliRaporlarTarihleResponse(oncekiAyinIlkGunu, bugun)?.onayliRaporlarTarihileReturn?.onayliRaporlarTarihleBeanArray);
//                    if (onayliRaporlar?.Length > 0)
//                    {
//                        var onayliRaporSheet = firmaWorkbook.AddWorksheet("Onayli Raporlar");
//                        onayliRaporSheet.Cell(1, 1).Value = "TCKN";
//                        onayliRaporSheet.Cell(1, 2).Value = "Ad Soyad";
//                        onayliRaporSheet.Cell(1, 3).Value = "Vaka";
//                        onayliRaporSheet.Cell(1, 4).Value = "Rapor Takip No";
//                        onayliRaporSheet.Cell(1, 5).Value = "Rapor Sıra No";
//                        onayliRaporSheet.Cell(1, 6).Value = "Poliklinik Tarihi";
//                        onayliRaporSheet.Cell(1, 7).Value = "İş Baş. Kont. Tarihi";

//                        int satir = 2;
//                        foreach (var onayliRapor in onayliRaporlar)
//                        {
//                            onayliRaporSheet.Cell(satir, 1).Value = onayliRapor.TCKIMLIKNO;
//                            onayliRaporSheet.Cell(satir, 2).Value = $"{onayliRapor.AD?.Trim()} {onayliRapor.SOYAD}";
//                            onayliRaporSheet.Cell(satir, 3).Value = onayliRapor.VAKAADI;
//                            onayliRaporSheet.Cell(satir, 4).Value = onayliRapor.RAPORTAKIPNO;
//                            onayliRaporSheet.Cell(satir, 5).Value = onayliRapor.RAPORSIRANO;
//                            onayliRaporSheet.Cell(satir, 6).Value = onayliRapor.POLIKLINIKTAR;
//                            onayliRaporSheet.Cell(satir, 7).Value = onayliRapor.ISBASKONTTAR;
//                            satir++;
//                        }
//                        onayliRaporVar = true;
//                    }

//                    //TarihSorguBean[] arsivRaporlar;
//                    //arsivRaporlar = await Task.Run(() => raporService.tarihSorguBeans(oncekiAyinIlkGunu, bugun));
//                    //if (arsivRaporlar?.Length > 0)
//                    //{
//                    //    var arsivSheet = firmaWorkbook.AddWorksheet("Arşiv Raporlar");
//                    //    arsivSheet.Cell(1, 1).Value = "TCKN";
//                    //    arsivSheet.Cell(1, 2).Value = "Ad Soyad";
//                    //    arsivSheet.Cell(1, 3).Value = "Vaka";
//                    //    arsivSheet.Cell(1, 4).Value = "Rapor Takip No";
//                    //    arsivSheet.Cell(1, 5).Value = "Rapor Sıra No";
//                    //    arsivSheet.Cell(1, 6).Value = "Poliklinik Tarihi";
//                    //    arsivSheet.Cell(1, 7).Value = "İş Baş. Kont. Tarihi";

//                    //    int satir = 2;
//                    //    foreach (var rapor in arsivRaporlar)
//                    //    {
//                    //        string onay = "";
//                    //        try
//                    //        {
//                    //            Console.WriteLine($"{rapor.SIGORTALIADSOYAD}, {rapor.TCKIMLIKNO}, {rapor.VAKAADI}");
//                    //            //var resp = raporService.RaporOnayla(
//                    //            //    rapor.TCKIMLIKNO,
//                    //            //    rapor.VAKA,
//                    //            //    rapor.MEDULARAPORID,
//                    //            //    "0",
//                    //            //    rapor.ABITTAR);
//                    //            //onay = resp.raporOnayReturn?.sonucAciklama ?? "Boş yanıt";
//                    //        }
//                    //        catch (Exception ex)
//                    //        {
//                    //            onay = "Onaylanamadı. Manuel kontrol et: " + ex.Message;
//                    //        }
//                    //        arsivSheet.Cell(satir, 5).Value = onay;
//                    //        satir++;
//                    //    }
//                    //    arsivVar = true;
//                    //}

//                    if (raporVar || mahsupVar || onayliRaporVar || arsivVar)
//                    {
//                        var tarihliKlasor = Path.Combine(anaKlasor, "FirmaRaporlari", DateTime.Today.ToString("dd.MM.yyyy"));
//                        Directory.CreateDirectory(tarihliKlasor);
//                        var firmaKlasoru = Path.Combine(tarihliKlasor, $"{firma.KullaniciKodu}-{firma.IsyeriKodu}");
//                        Directory.CreateDirectory(firmaKlasoru);
//                        var dosyaAdi = $"{firma.FirmaAdi}_{firma.Sgkisyeri}_{firma.KullaniciKodu}-{firma.IsyeriKodu}_{DateTime.Now:HHmmss}.xlsx";
//                        var dosyaYolu = Path.Combine(firmaKlasoru, dosyaAdi);

//                        firmaWorkbook.SaveAs(dosyaYolu);
//                        mailService.GonderFirmaTamamlandiMail(firma, firmaKlasoru, tarihliKlasor);
//                        _tamamlananFirmaSayisi++;
//                        firma.Durum = "İşlem tamamlandı.";
//                    }
//                    else
//                    {
//                        firma.Durum = "İlgili veri bulunamadı.";
//                    }
//                }

//                catch (Exception ex)
//                {
//                    firma.Durum = "Hata: " + ex.Message;
//                    LogHata(firma, ex.ToString());
//                }
//                finally
//                {
//                    semaphore.Release();
//                    Console.WriteLine($"[{firma.KullaniciKodu}-{firma.IsyeriKodu}] => {firma.Durum}");
//                }
//            });

//            await Task.WhenAll(tasks);

//            using var workbook = new XLWorkbook(excelYolu);
//            var ws = workbook.Worksheet(1);
//            excel.DurumlariYaz(firmalar, workbook, ws);
//            workbook.Save();
//            Console.WriteLine("Tüm işlemler tamamlandı.");
//            Thread.Sleep(2000);
//            mailService.GonderBitisMail(firmalar.Count, _tamamlananFirmaSayisi, excelYolu);
//            Console.ReadKey();
//        }

//        static ViziteGonderClient ConfiguredViziteClient()
//        {
//            var binding = new System.ServiceModel.BasicHttpsBinding
//            {
//                MaxReceivedMessageSize = 1234567890,
//                SendTimeout = TimeSpan.FromSeconds(30),
//                OpenTimeout = TimeSpan.FromSeconds(30),
//                ReceiveTimeout = TimeSpan.FromMinutes(5)
//            };
//            var endpoint = new System.ServiceModel.EndpointAddress("https://uyg.sgk.gov.tr/Ws_Vizite/services/ViziteGonder");
//            return new ViziteGonderClient(binding, endpoint);
//        }
//    }
//}
