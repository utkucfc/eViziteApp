using sgkEvizite;
using System;

namespace eViziteApp.Services
{
    public class BildirimService
    {
        private readonly ViziteGonderClient _client;
        private readonly string _kullaniciAdi;
        private readonly decimal _isyeriKodu;
        private readonly string _token;

        public BildirimService(ViziteGonderClient client, string kullaniciAdi, decimal isyeriKodu, string token)
        {
            _client = client;
            _kullaniciAdi = kullaniciAdi;
            _isyeriKodu = isyeriKodu;
            _token = token;
        }

        public string ManuelCalismazlikBildirimiGiris(string tckn, string raporBasTar, string iseBasTar, string nitelik)
        {
            var request = new manuelCalismazlikBildirimiGirisRequest(
                _kullaniciAdi, _isyeriKodu.ToString(), _token, tckn, raporBasTar, iseBasTar, nitelik
            );

            var response = _client.manuelCalismazlikBildirimiGiris(request);
            return $"Sonuç: {response.manuelCalismazlikBildirimiGirisReturn.sonucAciklama}";
        }

        public string ManuelCalismazlikBildirimiSil(string tckn, decimal id)
        {
            var request = new manuelCalismazlikBildirimiSilRequest(
                _kullaniciAdi, _isyeriKodu.ToString(), _token, id.ToString(), tckn
            );

            var response = _client.manuelCalismazlikBildirimiSil(request);
            return $"Sonuç: {response.manuelCalismazlikBildirimiSilReturn.sonucAciklama}";
        }

        public ManuelCalismazlikBean[] ManuelCalismazlikBildirimiGoruntu(string tckn)
        {
            var request = new manuelCalismazlikBildirimiGoruntuRequest(
                _kullaniciAdi, _isyeriKodu.ToString(), _token, tckn
            );

            var response = _client.manuelCalismazlikBildirimiGoruntu(request);
            return response.manuelCalismazlikBildirimiGoruntuReturn.manuelCalismazlikBean;
        }
    }
}
