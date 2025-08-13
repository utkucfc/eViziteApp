using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography.Xml;
using ClosedXML.Excel;

namespace eViziteApp
{
    public class FirmaModel
    {
        public string FirmaAdi { get; set; } = "";
        public string Sgkisyeri { get; set; } = "";
        public string KullaniciKodu { get; set; } = "";
        public decimal IsyeriKodu { get; set; }
        public string SistemSifresi { get; set; } = "";
        public string IsyeriSifresi { get; set; } = "";
        public string SorumluMailAdresi { get; set; } = "";
        public bool IsGormezlikOnay { get; set; }
        public bool Mahsuplasma { get; set; }
        public string Durum { get; set; } = "";
        public string Token { get; set; }
    }

    public class ExcelOperasyonlari
    {
        private readonly string _dosyaYolu;
        private Dictionary<string, int> _kolonIndexleri = new();

        public ExcelOperasyonlari(string dosyaYolu)
        {
            _dosyaYolu = dosyaYolu;
        }

        public List<FirmaModel> FirmalariOku()
        {
            var list = new List<FirmaModel>();

            using var workbook = new XLWorkbook(_dosyaYolu);
            var ws = workbook.Worksheet(1);
            var headerRow = ws.FirstRowUsed();
            var rows = ws.RangeUsed().RowsUsed().Skip(1).ToList();

            if (rows.Count < 1)
                throw new Exception("Excel dosyasında veri bulunamadı.");

            _kolonIndexleri = GetKolonIndexleri(headerRow);

            foreach (var row in rows)
            {
                try
                {
                    list.Add(new FirmaModel
                    {
                        FirmaAdi = row.Cell(_kolonIndexleri["ŞİRKET"]).GetString().Replace("  ", ""),
                        Sgkisyeri = row.Cell(_kolonIndexleri["SGK İŞYERİ"]).GetString().Replace("  ", ""),
                        KullaniciKodu = row.Cell(_kolonIndexleri["KULLANICI KODU"]).GetString().Replace(" ", "").Split('-')[0].Trim(),
                        IsyeriKodu = decimal.Parse(row.Cell(_kolonIndexleri["KULLANICI KODU"]).GetString().Replace(" ", "").Split('-')[1].Trim()),
                        SistemSifresi = row.Cell(_kolonIndexleri["SİSTEM ŞİFRESİ"]).GetString().Replace(" ", ""),
                        IsyeriSifresi = row.Cell(_kolonIndexleri["İŞYERİ ŞİFRESİ"]).GetString().Replace(" ", ""),
                        SorumluMailAdresi = row.Cell(_kolonIndexleri["Sorumlu Mail Adresi"]).GetString().Replace(" ", ""),
                        IsGormezlikOnay = row.Cell(_kolonIndexleri["İş Göremezlik Onay"]).GetString().Replace(" ", "") == "1" ? true : false,
                        Mahsuplasma = row.Cell(_kolonIndexleri["Mahsuplaşma"]).GetString().Replace(" ", "") == "1" ? true : false,
                    });
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Satır işlenemedi: {ex.Message}");
                }
            }

            return list;
        }

        private Dictionary<string, int> GetKolonIndexleri(IXLRow headerRow)
        {
            var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var cell in headerRow.Cells())
            {
                string header = cell.GetString().Trim();
                if (!string.IsNullOrWhiteSpace(header))
                {
                    dict[header] = cell.Address.ColumnNumber;
                }
            }

            // Kontrol amaçlı zorunlu kolonlar varsa burada kontrol edebilirsin
            if (!dict.ContainsKey("ŞİRKET") || !dict.ContainsKey("SGK İŞYERİ") || !dict.ContainsKey("KULLANICI KODU"))
                throw new Exception("Excel dosyasında zorunlu kolon(lar) eksik.");

            return dict;
        }

        public void DurumlariYaz(List<FirmaModel> firmalar, XLWorkbook workbook, IXLWorksheet ws)
        {
            var rows = ws.RangeUsed().RowsUsed().ToList();
            var header = rows[0];

            var kolonIndexleri = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var cell in header.Cells())
            {
                string baslik = cell.GetString().Trim();
                Console.WriteLine("baslik: " + baslik);
                if (!string.IsNullOrEmpty(baslik))
                    kolonIndexleri[baslik] = cell.Address.ColumnNumber;
            }

            // "Durum" kolonu zaten varsa önce sil
            if (kolonIndexleri.ContainsKey("Durum"))
            {
                int eskiDurumKolonu = kolonIndexleri["Durum"];
                ws.Column(eskiDurumKolonu).Delete();
                kolonIndexleri.Remove("Durum");
            }

            // Yeni Durum kolonu konumunu belirle
            int durumKolon = header.LastCellUsed().Address.ColumnNumber + 1;
            ws.Cell(1, durumKolon).Value = "Durum";
            kolonIndexleri["Durum"] = durumKolon;


            foreach (var row in rows.Skip(1))
            {
                try
                {
                    if (!row.Cell(kolonIndexleri["KULLANICI KODU"]).GetString().Contains("-"))
                    {
                        //hata fırlat catch'e düşsün
                        throw new Exception("Kullanıcı kodu eksik veya hatalı formatta.");
                    }
                    string kullaniciKodu = row.Cell(kolonIndexleri["KULLANICI KODU"]).GetString().Split('-')[0].Replace(" ", "").Trim();
                    string isyeriKoduStr = row.Cell(kolonIndexleri["KULLANICI KODU"]).GetString().Split('-')[1].Replace(" ", "").Trim();
                    if (!decimal.TryParse(isyeriKoduStr, out var isyeriKodu))
                        continue;

                    var firma = firmalar.FirstOrDefault(f =>
                        f.KullaniciKodu == kullaniciKodu &&
                        f.IsyeriKodu == isyeriKodu);

                    Console.WriteLine("firma: " + firma?.KullaniciKodu);
                    if (firma != null)
                    {
                        row.Cell(durumKolon).Value = firma.Durum;
                        Console.WriteLine("durum: " + firma?.Durum);
                    }
                    else if (kullaniciKodu == null || isyeriKoduStr == null)
                    {
                        row.Cell(durumKolon).Value = "Firma Kodu Hatalı";
                    }
                    else
                    {
                        row.Cell(durumKolon).Value = "Firma Kodu Hatalı Olabilir - Manuel Kontrol Edin";
                        Console.WriteLine("durum: Firma Kodu Hatalı Olabilir - Manuel Kontrol Edin");
                    }
                }
                catch (Exception ex)
                {
                    row.Cell(durumKolon).Value = $"Manuel Kontrol Edin ({ex.Message})";
                    continue;
                }
            }
        }
    }
}
