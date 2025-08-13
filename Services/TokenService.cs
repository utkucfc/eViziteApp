using eViziteApp;
using sgkEvizite;
using System.Collections.Concurrent;
using System.Text.Json;

public class TokenService
{
    static string TokenKlasoru = Path.Combine(Program.anaKlasor, "tokens");
    private static readonly ConcurrentDictionary<string, object> FirmaKilidi = new();

    public async Task<string?> GetTokenAsync(FirmaModel firma, ViziteGonderClient client)
    {
        Directory.CreateDirectory(TokenKlasoru);
        string dosyaAdi = $"{firma.KullaniciKodu}-{firma.IsyeriKodu}.json";
        string dosyaYolu = Path.Combine(TokenKlasoru, dosyaAdi);

        string firmaKey = $"{firma.KullaniciKodu}-{firma.IsyeriKodu}";
        var kilit = FirmaKilidi.GetOrAdd(firmaKey, _ => new object());

        TokenInfo? token = null;

        lock (kilit)
        {
            // Token dosyası varsa oku
            if (File.Exists(dosyaYolu))
            {
                try
                {
                    var json = File.ReadAllText(dosyaYolu);
                    token = JsonSerializer.Deserialize<TokenInfo>(json);
                }
                catch (Exception ex)
                {
                    firma.Durum = "Token JSON okunamadı: " + ex.Message;
                    return null;
                }
            }

            // Token geçerliyse onu kullan
            if (token != null &&
                !string.IsNullOrEmpty(token.Token) &&
                (DateTime.Now - token.AlinmaZamani).TotalMinutes < 30)
            {
                firma.Durum = "Token başarıyla okundu (önceden alınmış)";
                return token.Token;
            }

            // Token süresi geçmişse yeni token al
            try
            {
                var loginResponse = client.wsLogin(new wsLoginRequest(
                    firma.KullaniciKodu,
                    firma.IsyeriKodu.ToString(),
                    firma.IsyeriSifresi));

                if (loginResponse?.wsLoginReturn?.sonucKod == 0)
                {
                    var yeniToken = loginResponse.wsLoginReturn.wsToken;
                    token = new TokenInfo
                    {
                        Token = yeniToken,
                        AlinmaZamani = DateTime.Now
                    };

                    var json = JsonSerializer.Serialize(token, new JsonSerializerOptions { WriteIndented = true });
                    File.WriteAllText(dosyaYolu, json);

                    firma.Durum = "Yeni token alındı";
                    return yeniToken;
                }
                else
                {
                    firma.Durum = "Token alınamadı: " + (loginResponse?.wsLoginReturn?.sonucAciklama ?? "Bilinmeyen hata");
                    return null;
                }
            }
            catch (Exception ex)
            {
                firma.Durum = "Token servis hatası: " + ex.Message;
                return null;
            }
        }
    }
}
