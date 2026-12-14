using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Cryptforge.Server.Client
{
    // ITransport over System.Net.Http.HttpClient (available to Unity's .NET Standard 2.1 profile). A timeout or a failed
    // connection is a TransportException; any HTTP status is an answer.
    public sealed class HttpClientTransport : ITransport
    {
        private readonly HttpClient _http;

        public HttpClientTransport(HttpClient http)
        {
            _http = http ?? throw new ArgumentNullException(nameof(http));
        }

        public async Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation)
        {
            using var message = new HttpRequestMessage(new HttpMethod(request.Method), request.Path);
            foreach (KeyValuePair<string, string> header in request.Headers)
                message.Headers.TryAddWithoutValidation(header.Key, header.Value);
            if (request.Body != null)
                message.Content = new StringContent(request.Body, Encoding.UTF8, "application/json");
            try
            {
                using HttpResponseMessage response = await _http.SendAsync(message, cancellation).ConfigureAwait(false);
                string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                TimeSpan? retryAfter = response.Headers.RetryAfter?.Delta;
                return new TransportResponse
                {
                    Status = (int)response.StatusCode, Body = body,
                    RetryAfterSeconds = retryAfter.HasValue ? (int)Math.Ceiling(retryAfter.Value.TotalSeconds) : 0,
                };
            }
            catch (HttpRequestException e)
            {
                throw new TransportException("The request failed.", e);
            }
            catch (TaskCanceledException e) when (!cancellation.IsCancellationRequested)
            {
                throw new TransportException("The request timed out.", e);
            }
        }
    }
}
