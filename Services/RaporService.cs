using sgkEvizite;
using System;

namespace eViziteApp.Services
{
    public class RaporService
    {
        private readonly ViziteGonderClient _client;
        private readonly string _kullaniciKodu;
        private readonly decimal _isyeriKodu;
        private readonly string _token;

        public RaporService(ViziteGonderClient client, string kullaniciKodu, decimal isyeriKodu, string token)
        {
            _client = client;
            _kullaniciKodu = kullaniciKodu;
            _isyeriKodu = isyeriKodu;
            _token = token;
        }

        public CevapRapor RaporAraTarihle(string tarih)
        {
            var request = new raporAramaTarihileRequest(_kullaniciKodu, _isyeriKodu.ToString(), _token, tarih);
            return _client.raporAramaTarihile(request).raporAramaTarihileReturn;
        }

        //public TarihSorguBean[] tarihSorguBeans(string tarih1, string tarih2)
        //{
        //    var request = new hasIsKazSorguTarihleRequest
        //    {
        //        kullaniciAdi = _kullaniciKodu,
        //        isyeriKodu = _isyeriKodu.ToString(),
        //        wsToken = _token,
        //        tarih = tarih1,
        //        tarih2 = tarih2
        //    };

        //    return _client.hasIsKazSorguTarihle(request).hasIsKazSorguTarihleReturn.tarihSorguBean;
        //}

        public raporOnayResponse RaporOnayla(string tckn, string vaka, string medulaRaporId, string nitelikDurumu, string tarih)
        {
            var request = new raporOnayRequest(
                _kullaniciKodu,
                _isyeriKodu.ToString(),
                _token,
                tckn,
                vaka.ToString(),
                medulaRaporId.ToString(),
                nitelikDurumu,// \"0\" = çalışmamıştır, \"1\" = çalışmıştır
                tarih

            );

            var response = _client.raporOnay(request);
            return response;
        }

        public onayliRaporlarTarihileResponse onayliRaporlarTarihleResponse
            (string baslangic, string bitis)
        {
            var request = new onayliRaporlarTarihileRequest(_kullaniciKodu, _isyeriKodu.ToString(), _token, baslangic, bitis);
            return _client.onayliRaporlarTarihile(request);
        }
    }
}
