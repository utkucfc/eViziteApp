using System;
using DocumentFormat.OpenXml.Drawing;
using DocumentFormat.OpenXml.Wordprocessing;
using sgkEvizite;

namespace eViziteApp.Services
{
    public class MahsuplastirmaService
    {
        private readonly ViziteGonderClient _client;
        private readonly string _kullaniciKodu;
        private readonly string _isyeriKodu;
        private readonly string _token;

        public MahsuplastirmaService(ViziteGonderClient client, string kullaniciKodu, decimal isyeriKodu, string token)
        {
            _client = client;
            _kullaniciKodu = kullaniciKodu;
            _isyeriKodu = isyeriKodu.ToString();
            _token = token;
        }

        public MakbuzRaporBean[] MahsuplastirmaTarihleListele(string baslangic, string bitis)
        {
            var request = new mahsuplastirmaOnayListesiSorguTarihleRequest()
            {
                kullaniciAdi = _kullaniciKodu,
                isyeriKodu = _isyeriKodu,
                wsToken = _token,
                tarih = baslangic,
                tarih2 = bitis
            };

            var requestBean = _client.mahsuplastirmaOnayListesiSorguTarihle(request).mahsuplastirmaOnayListesiSorguTarihleReturn.makbuzRaporBean;
            return requestBean;
        }


        public mahsuplastirmaOnayResponse MahsuplaOnayla(string tckn, string vakaAdi, string id, string baslangic, string bitis, string odenenTutar)
        {
            var request = new mahsuplastirmaOnayRequest(
                _kullaniciKodu,
                _isyeriKodu,
                _token,
                tckn,
                vakaAdi,
                id,
                baslangic,
                bitis,
                odenenTutar.Replace(',', '.')
                );

            var response = _client.mahsuplastirmaOnay(request);
            return response;
        }
    }
}
