using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Durak.Client.Tests.EditMode
{
    internal sealed class LoopbackServer : IDisposable
    {
        public readonly List<(string Method, string Path, string Authorization, string Body)> Requests = new();

        public string AnswerBody = string.Empty;

        private readonly HttpListener _listener = new();

        public LoopbackServer()
        {
            Authority = $"127.0.0.1:{FreePort()}";
            _listener.Prefixes.Add($"http://{Authority}/");
            _listener.Start();
        }

        public string Authority { get; }

        public void Answer(params int[] statusCodes) => _ = AnswerAsync(statusCodes);

        public void Dispose() => _listener.Close();

        private async Task AnswerAsync(int[] statusCodes)
        {
            foreach (var statusCode in statusCodes)
            {
                var exchange = await _listener.GetContextAsync();
                using var body = new StreamReader(exchange.Request.InputStream);
                Requests.Add((
                    exchange.Request.HttpMethod,
                    exchange.Request.Url.AbsolutePath,
                    exchange.Request.Headers["Authorization"],
                    await body.ReadToEndAsync()));
                exchange.Response.StatusCode = statusCode;
                exchange.Response.Close(Encoding.UTF8.GetBytes(AnswerBody), willBlock: false);
            }
        }

        private static int FreePort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }
    }
}
