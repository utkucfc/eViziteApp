using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace eViziteApp.Services
{
    public class DataModel
    {
        public int KontrolEdilenFirmaSayisi { get; set; }
        public int KontrolEdilenRaporSayisi { get; set; }
        public int OnaylananRaporSayisi { get; set; }
        public int OnayliRaporKaydetmeSayisi { get; set; }
        public int IslemYapilanFirmaSayisi { get; set; }
        public int KontrolEdilenMahsuplasmaSayisi { get; set; }
        public int OnaylananMahsuplasmaSayisi { get; set; }
    }
    public class DataAnalyseService
    {
        static string DataKlasoru = Path.Combine(Program.anaKlasor, "data");

        //DataModel olarak parametre alan ve json dosyasındaki sayılarla datamodel'deki sayıları toplayıp aynı json dosyasına kaydeden kodu yaz
        public static void KaydetDataModel(DataModel dataModel)
        {
            Directory.CreateDirectory(DataKlasoru);
            string dosyaYolu = Path.Combine(DataKlasoru, "dataAnalyse.json");
            try
            {
                if (File.Exists(dosyaYolu))
                {
                    var json = File.ReadAllText(dosyaYolu);
                    var mevcutDataModel = System.Text.Json.JsonSerializer.Deserialize<DataModel>(json) ?? new DataModel();

                    mevcutDataModel.KontrolEdilenFirmaSayisi += dataModel.KontrolEdilenFirmaSayisi;
                    mevcutDataModel.KontrolEdilenRaporSayisi += dataModel.KontrolEdilenRaporSayisi;
                    mevcutDataModel.OnaylananRaporSayisi += dataModel.OnaylananRaporSayisi;
                    mevcutDataModel.OnayliRaporKaydetmeSayisi += dataModel.OnayliRaporKaydetmeSayisi;
                    mevcutDataModel.IslemYapilanFirmaSayisi += dataModel.IslemYapilanFirmaSayisi;
                    mevcutDataModel.KontrolEdilenMahsuplasmaSayisi += dataModel.KontrolEdilenMahsuplasmaSayisi;
                    mevcutDataModel.OnaylananMahsuplasmaSayisi += dataModel.OnaylananMahsuplasmaSayisi;
                    json = System.Text.Json.JsonSerializer.Serialize(mevcutDataModel);
                    File.WriteAllText(dosyaYolu, json);
                }
                else
                {
                    var json = System.Text.Json.JsonSerializer.Serialize(dataModel);
                    File.WriteAllText(dosyaYolu, json);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Data JSON kaydedilemedi: " + ex.Message);
            }
        }
    }
}
