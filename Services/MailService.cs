using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Mail;
using System.Text;

namespace eViziteApp.Services
{
    public class MailService
    {
        private readonly string smtpServer = "smtp.office365.com";
        private readonly int smtpPort = 587;
        private readonly string smtpUser = "rpa@sistemglobal.com.tr";
        private readonly string smtpPass = "Sistem2022*";

        private readonly string[] ccList = new[]
        {

            //"utku.cifci@sistemglobal.com.tr"
            "eda.uzumcu@sistemglobal.com.tr",
            "selda.caliskan@sistemglobal.com.tr"
        };

        private readonly string[] bccList = new[]
        {
            "burce.cesur@sistemglobal.com.tr",
            "utku.cifci@sistemglobal.com.tr",
            "hilal.besik@sistemglobal.com.tr",
            "ali.asir@sistemglobal.com.tr"
        };

        public void GonderBaslangicMail(int firmaSayisi)
        {
            string html = GetBaslangicHtml("Başladı", firmaSayisi);
            Gonder("rpa@sistemglobal.com.tr", html, "E-Vizite | Başladı");
        }

        public void GonderBitisMail(int firmaSayisi, int tamamlanan, string finalExcelPath)
        {
            string html = GetBitisHtml("Tamamlandı", firmaSayisi, tamamlanan);
            Gonder("rpa@sistemglobal.com.tr", html, "E-Vizite | Tamamlandı", finalExcelPath);
        }

        public void GonderFirmaTamamlandiMail(FirmaModel firma, string klasorYolu, string zipinKaydedilecegiKlasor)
        {
            if (string.IsNullOrWhiteSpace(firma.SorumluMailAdresi))
                return;

            string zipAdi = $"{firma.FirmaAdi}_{firma.Sgkisyeri}_{firma.KullaniciKodu}-{firma.IsyeriKodu}_{DateTime.Now:HHmmss}.zip";
            string zipYolu = Path.Combine(zipinKaydedilecegiKlasor, zipAdi);

            // ZIP dosyasını oluştur
            try
            {
                // Aynı isimde zip varsa ve erişilemiyorsa retry
                if (File.Exists(zipYolu))
                {
                    try
                    {
                        File.Delete(zipYolu);
                    }
                    catch
                    {
                        int attempts = 0;
                        while (File.Exists(zipYolu) && attempts < 5)
                        {
                            Thread.Sleep(1000);
                            attempts++;
                            try { File.Delete(zipYolu); } catch { /* yoksay */ }
                        }
                    }
                }

                ZipFile.CreateFromDirectory(klasorYolu, zipYolu);
            }
            catch (IOException ioEx)
            {
                firma.Durum = $"ZIP oluşturulamadı: {ioEx.Message}";
                Console.WriteLine($"ZIP IO Hatası: {ioEx.Message}");
                return;
            }
            catch (Exception ex)
            {
                firma.Durum = $"ZIP hata: {ex.Message}";
                Console.WriteLine($"ZIP genel hata: {ex.Message}");
                return;
            }
            string html = GetFirmaHtml(firma);
            Gonder(firma.SorumluMailAdresi, html, $"E-Vizite | {firma.FirmaAdi} - {firma.Sgkisyeri}", zipYolu);
        }

        private void Gonder(string to, string htmlBody, string subject, string attachmentPath = null)
        {
            try
            {
                var mail = new MailMessage
                {
                    From = new MailAddress(smtpUser, "RPA Robot"),
                    Subject = subject,
                    Body = htmlBody,
                    IsBodyHtml = true,
                    BodyEncoding = Encoding.UTF8
                };

                mail.To.Add(to);
                foreach (var cc in ccList) mail.CC.Add(cc);
                foreach (var bcc in bccList) mail.Bcc.Add(bcc);

                if (!string.IsNullOrWhiteSpace(attachmentPath) && File.Exists(attachmentPath))
                    mail.Attachments.Add(new Attachment(attachmentPath));

                using var client = new SmtpClient(smtpServer, smtpPort)
                {
                    Credentials = new NetworkCredential(smtpUser, smtpPass),
                    EnableSsl = true
                };

                bool success = false;
                int retryCount = 0;
                while (!success && retryCount < 3)
                {
                    try
                    {
                        client.Send(mail);
                        success = true;
                    }
                    catch (SmtpException smtpEx) when (smtpEx.Message.Contains("4.3.2"))
                    {
                        Console.WriteLine("[SMTP Retry] Sınır aşıldı, tekrar deneniyor...");
                        retryCount++;
                        Thread.Sleep(2000);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[MailService] Mail gönderilemedi: {ex.Message}");
            }
        }

        private string GetBaslangicHtml(string mailDurum, int excelSatirSayisi) => $@"
<!DOCTYPE html>
<html lang=""tr"">

<head>
  <meta charset=""UTF-8"" />
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
  <style>
    body {{
      margin: 0;
      padding: 0;
      background-color: #f4f1ec;
      font-family: 'Segoe UI', sans-serif;
    }}

    table {{
      border-collapse: collapse;
    }}

    .container {{
      width: 600px;
      border-radius: 10px;
      box-shadow: 0 5px 15px rgba(0, 0, 0, 0.05);
      overflow: hidden;
      background-color: #ffffff;
    }}

    .header {{
      padding: 40px 30px;
      text-align: center;
      background-color: #F07F2E;
    }}

    .header h1 {{
      color: #ffffff;
      margin: 0;
      font-size: 28px;
    }}

    .header p {{
      color: #fff3e5;
      font-size: 16px;
      margin-top: 10px;
    }}

    .content {{
      padding: 30px;
    }}

    .content h2 {{
      color: #4A3F35;
      font-size: 22px;
      margin: 0 0 15px;
    }}

    .content p {{
      color: #5c5148;
      font-size: 16px;
      line-height: 1.6;
      margin: 0 0 25px;
    }}

    .info-box {{
	  display: flex;
      background-color: #FDF6F0;
      border-left: 4px solid #F07F2E;
      padding: 20px;
      border-radius: 6px;
      font-size: 15px;
      color: #4A3F35;
      width: 100%;
    }}

    .info-box p {{
      margin: 0 0 10px;
    }}

    .cta-button {{
      text-align: center;
      margin: 30px 0;
    }}

    .btn {{
      background-color: #F07F2E;
      color: #ffffff;
      padding: 14px 28px;
      text-decoration: none;
      font-size: 16px;
      border-radius: 6px;
      display: inline-block;
    }}

    .footer {{
      background-color: #f5f5f5;
      padding: 20px;
      text-align: center;
      font-size: 12px;
      color: #8c7f75;
    }}

    .footer a {{
      color: #F07F2E;
      text-decoration: none;
    }}

    @media only screen and (max-width: 600px) {{
      .container {{
        width: 100% !important;
        padding: 10px !important;
      }}

      .content {{
        padding: 20px !important;
      }}

      .info-box {{
        padding: 15px !important;
        font-size: 14px !important;
      }}

      .btn {{
        width: 100% !important;
      }}
    }}
  </style>
</head>

<body>
  <table width=""100%"" cellpadding=""0"" cellspacing=""0"" bgcolor=""#f4f1ec"">
    <tr>
      <td align=""center"" style=""padding: 40px 0;"">
        <table class=""container"" cellpadding=""0"" cellspacing=""0"">

          <!-- Header -->
          <tr>
            <td class=""header"">
              <h1>&#x1F680; E-Vizite | {mailDurum}</h1>
              <p>
                Rapor Onaylama, Arşivleme, Onaylanan Raporlar ve Mahsuplaştırma <br />
              </p>
            </td>
          </tr>

          <!-- Body -->
          <tr>
            <td class=""content"">
              <h2>&#x1F4CD; Robot Çalışması {mailDurum}</h2>
              <p>
                <b>İş Kazası</b>, <b>Hastalık</b>, <b>Analık</b> kayıtlarının onaylanması,<br />
                <b>Arşiv</b> kayıtlarının onaylanması,<br />
                <b>Onaylanan Raporlar</b> kayıtlarının arşivlenmesi,<br />
                <b>Mahsuplaştırma</b> kayıtlarının onaylanması,<br /><br />
                işlemleri için robot çalışması <b>{mailDurum.ToLower()}</b>.
              </p>

              <!-- Info Box -->
              <table class=""info-box"" cellpadding=""0"" cellspacing=""0"">
                <tr>
                  <td>
                    <p>&#x1F4C5; <strong>Durum:</strong> {mailDurum}</p>
                    <p>&#x1F4CD; <strong>Firma Sayısı:</strong> {excelSatirSayisi}</p>
                  </td>
                </tr>
              </table>

              <!-- CTA Button -->
              <div class=""cta-button"">
                <a href=""mailto:utku.cifci@sistemglobal.com.tr,hilal.besik@sistemglobal.com.tr,ali.asir@sistemglobal.com.tr,rpa@sistemglobal.com.tr?cc=burce.cesur@sistemglobal.com.tr,tugce.balarisi@sistemglobal.com.tr"" target=""_blank"" class=""btn"">
                  RPA Ekibiyle İletişime Geç!
                </a>
              </div>
            </td>
          </tr>

          <!-- Footer -->
          <tr>
            <td class=""footer"">
              Bu e-posta <strong>otomatik</strong> olarak gönderilmiştir, lütfen yanıtlamayınız.<br />
              © 2025 <a href=""https://sistemglobal.com.tr"">Sistem Global</a> Danışmanlık A.Ş.
            </td>
          </tr>

        </table>
      </td>
    </tr>
  </table>
</body>

</html>
";
        private string GetBitisHtml(string mailDurum, int excelSatirSayisi, int tamamlananFirmaSayisi) => $@"
<!DOCTYPE html>
<html lang=""tr"">
<head>
  <meta charset=""UTF-8"" />
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
  <style>
    body {{
      margin: 0;
      padding: 0;
      background-color: #f4f1ec;
      font-family: 'Segoe UI', sans-serif;
    }}
    table {{ border-collapse: collapse; }}
    .container {{
      width: 600px;
      border-radius: 10px;
      box-shadow: 0 5px 15px rgba(0, 0, 0, 0.05);
      overflow: hidden;
      background-color: #ffffff;
    }}
    .header {{
      padding: 40px 30px;
      text-align: center;
      background-color: #F07F2E;
    }}
    .header h1 {{
      color: #ffffff;
      margin: 0;
      font-size: 28px;
    }}
    .header p {{
      color: #fff3e5;
      font-size: 16px;
      margin-top: 10px;
    }}
    .content {{
      padding: 30px;
    }}
    .content h2 {{
      color: #4A3F35;
      font-size: 22px;
      margin: 0 0 15px;
    }}
    .content p {{
      color: #5c5148;
      font-size: 16px;
      line-height: 1.6;
      margin: 0 0 25px;
    }}
    .info-box {{
      display: flex;
      background-color: #FDF6F0;
      border-left: 4px solid #F07F2E;
      padding: 20px;
      border-radius: 6px;
      font-size: 15px;
      color: #4A3F35;
      width: 100%;
    }}
    .info-box p {{
      margin: 0 0 10px;
    }}
    .cta-button {{
      text-align: center;
      margin: 30px 0;
    }}
    .btn {{
      background-color: #F07F2E;
      color: #ffffff;
      padding: 14px 28px;
      text-decoration: none;
      font-size: 16px;
      border-radius: 6px;
      display: inline-block;
    }}
    .footer {{
      background-color: #f5f5f5;
      padding: 20px;
      text-align: center;
      font-size: 12px;
      color: #8c7f75;
    }}
    .footer a {{
      color: #F07F2E;
      text-decoration: none;
    }}
    @media only screen and (max-width: 600px) {{
      .container {{
        width: 100% !important;
        padding: 10px !important;
      }}
      .content {{
        padding: 20px !important;
      }}
      .info-box {{
        padding: 15px !important;
        font-size: 14px !important;
      }}
      .btn {{
        width: 100% !important;
      }}
    }}
  </style>
</head>
<body>
  <table width=""100%"" cellpadding=""0"" cellspacing=""0"" bgcolor=""#f4f1ec"">
    <tr>
      <td align=""center"" style=""padding: 40px 0;"">
        <table class=""container"" cellpadding=""0"" cellspacing=""0"">
          <tr>
            <td class=""header"">
              <h1>&#x1F680; E-Vizite | {mailDurum}</h1>
              <p>Rapor Onaylama, Arşivleme, Onaylanan Raporlar ve Mahsuplaştırma <br /></p>
            </td>
          </tr>
          <tr>
            <td class=""content"">
              <h2>&#x1F4CD; Robot Çalışması {mailDurum}</h2>
              <p>
                <b>İş Kazası</b>, <b>Hastalık</b>, <b>Analık</b> kayıtlarının onaylanması,<br />
                <b>Arşiv</b> kayıtlarının onaylanması,<br />
                <b>Onaylanan Raporlar</b> kayıtlarının arşivlenmesi,<br />
                <b>Mahsuplaştırma</b> kayıtlarının onaylanması,<br /><br />
                işlemleri için robot çalışması <b>{mailDurum.ToLower()}</b>.
              </p>
              <table class=""info-box"" cellpadding=""0"" cellspacing=""0"">
                <tr>
                  <td>
                    <p>&#x1F4C5; <strong>Durum:</strong> {mailDurum}</p>
                    <p>&#x1F4CD; <strong>Firma Sayısı:</strong> {excelSatirSayisi}</p>
                    <p>&#x2705; <strong>Mail Atılan Firma Sayısı:</strong> {tamamlananFirmaSayisi} (Tüm firmalar kontrol edilmiştir.)</p>
                  </td>
                </tr>
              </table>
              <div class=""cta-button"">
                <a href=""mailto:utku.cifci@sistemglobal.com.tr,hilal.besik@sistemglobal.com.tr,ali.asir@sistemglobal.com.tr,rpa@sistemglobal.com.tr?cc=burce.cesur@sistemglobal.com.tr,tugce.balarisi@sistemglobal.com.tr"" target=""_blank"" class=""btn"">
                  RPA Ekibiyle İletişime Geç!
                </a>
              </div>
            </td>
          </tr>
          <tr>
            <td class=""footer"">
              Bu e-posta <strong>otomatik</strong> olarak gönderilmiştir, lütfen yanıtlamayınız.<br />
              © 2025 <a href=""https://sistemglobal.com.tr"">Sistem Global</a> Danışmanlık A.Ş.
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>";


        private string GetFirmaHtml(FirmaModel firma) => $@"
<!DOCTYPE html>
<html lang=""tr"">

<head>
  <meta charset=""UTF-8"" />
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
  <style>
    body {{
      margin: 0;
      padding: 0;
      background-color: #f4f1ec;
      font-family: 'Segoe UI', sans-serif;
    }}

    table {{
      border-collapse: collapse;
    }}

    .container {{
      width: 600px;
      border-radius: 10px;
      box-shadow: 0 5px 15px rgba(0, 0, 0, 0.05);
      overflow: hidden;
      background-color: #ffffff;
    }}

    .header {{
      padding: 40px 30px;
      text-align: center;
      background-color: #F07F2E;
    }}

    .header h1 {{
      color: #ffffff;
      margin: 0;
      font-size: 28px;
    }}

    .header p {{
      color: #fff3e5;
      font-size: 16px;
      margin-top: 10px;
    }}

    .content {{
      padding: 30px;
    }}

    .content p {{
      color: #5c5148;
      font-size: 16px;
      line-height: 1.6;
      margin: 0 0 25px;
    }}

    .info-box {{
      background-color: #FDF6F0;
      border-left: 4px solid #F07F2E;
      padding: 20px;
      border-radius: 6px;
      font-size: 15px;
      color: #4A3F35;
      width: 100%;
      display: flex;
    }}

    .info-box p {{
      margin: 0 0 10px;
    }}

    .footer {{
      background-color: #f5f5f5;
      padding: 20px;
      text-align: center;
      font-size: 12px;
      color: #8c7f75;
    }}

    .footer a {{
      color: #F07F2E;
      text-decoration: none;
    }}

    @media only screen and (max-width: 600px) {{
      .container {{
        width: 100% !important;
        padding: 10px !important;
      }}

      .content {{
        padding: 20px !important;
      }}

      .info-box {{
        padding: 15px !important;
        font-size: 14px !important;
        flex-direction: column !important;
      }}
    }}
  </style>
</head>

<body>
  <table width=""100%"" cellpadding=""0"" cellspacing=""0"" bgcolor=""#f4f1ec"">
    <tr>
      <td align=""center"" style=""padding: 40px 0;"">
        <table class=""container"" cellpadding=""0"" cellspacing=""0"">

          <!-- Header -->
          <tr>
            <td class=""header"">
              <h1>&#x1F680; E-Vizite | {firma.FirmaAdi + "-" + firma.Sgkisyeri}</h1>
              <p>
                Rapor Onaylama, Arşivleme, Onaylanan Raporlar ve Mahsuplaştırma <br />
              </p>
            </td>
          </tr>

          <!-- Body -->
          <tr>
            <td class=""content"">
              <p>
                <b>İş Kazası</b>, <b>Hastalık</b>, <b>Analık</b> kayıtlarının onaylanması,<br />
                <b>Arşiv</b> kayıtlarının onaylanması,<br />
                <b>Onaylanan Raporlar</b> kayıtlarının arşivlenmesi,<br />
                <b>Mahsuplaştırma</b> kayıtlarının onaylanması,<br /><br />
                işlemleri için işlem yapılan kayıtlar <b>ektedir.</b>
              </p>

              <!-- Info Box -->
              <table class=""info-box"" cellpadding=""0"" cellspacing=""0"">
                <tr>
                  <td>
                    <p>&#x1F4C5; <strong>Firma Adı:</strong> {firma.FirmaAdi}</p>
                    <p>&#x1F552; <strong>Firma Kodu:</strong> {firma.KullaniciKodu + "-" + firma.IsyeriKodu}</p>
                  </td>
                </tr>
              </table>
            </td>
          </tr>

          <!-- Footer -->
          <tr>
            <td class=""footer"">
              Bu e-posta <strong>otomatik</strong> olarak gönderilmiştir, lütfen yanıtlamayınız.<br />
              © 2025 <a href=""https://sistemglobal.com.tr"">Sistem Global</a> Danışmanlık A.Ş.
            </td>
          </tr>

        </table>
      </td>
    </tr>
  </table>
</body>

</html>
";
    }
}
