using System;
using System.IO;
using System.ServiceModel;
using System.ServiceModel.Channels;
using System.ServiceModel.Dispatcher;
using System.Text;

public class MessageLogger : IClientMessageInspector
{
    public object BeforeSendRequest(ref Message request, IClientChannel channel)
    {
        try
        {
            var buffer = request.CreateBufferedCopy(Int32.MaxValue);
            var copy = buffer.CreateMessage();
            request = buffer.CreateMessage();

            // Request Body
            var bodyWriter = new StringBuilder();
            using (var writer = new StringWriter(bodyWriter))
            {
                copy.WriteMessage(System.Xml.XmlWriter.Create(writer));
            }

            // Request Headers
            var headerBuilder = new StringBuilder();
            for (int i = 0; i < request.Headers.Count; i++)
            {
                var header = request.Headers[i];
                headerBuilder.AppendLine($"{header.Name}: {header.Namespace}");
            }

            // Log oluştur
            string log = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]\nHEADERS:\n{headerBuilder}\n\nBODY:\n{bodyWriter}\n------------------------\n";

            string logDir = Path.Combine("C:\\RPA_SURECLER", "WsLog");
            Directory.CreateDirectory(logDir);
            string logPath = Path.Combine(logDir, $"request_log_{DateTime.Now:yyyyMMdd}.txt");

            File.AppendAllText(logPath, log);
        }
        catch
        {
            // log hatasını bastır
        }

        return null;
    }

    public void AfterReceiveReply(ref Message reply, object correlationState)
    {
        // İsteğe bağlı: response loglamak isterseniz burada yapabilirsiniz
    }
}
