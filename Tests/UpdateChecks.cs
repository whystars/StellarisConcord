// SPDX-License-Identifier: GPL-3.0-only
using SMT;

sealed class InlineProgress(Action<Transfer> callback) : IProgress<Transfer>
{
    public void Report(Transfer value) => callback(value);
}

sealed class DelayedFeed(byte[] data, byte[] signature) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (!path.StartsWith("/proxy/")) await Task.Delay(100, token);
        return new() { Content = new ByteArrayContent(path.EndsWith(".sig") ? signature : data) };
    }
}

sealed class InterruptedTransfer(byte[] data) : HttpMessageHandler
{
    sealed class PartialStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default) =>
            Position == 0 ? base.ReadAsync(buffer[..2], token) : throw new IOException("simulated interruption");
    }
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        return Task.FromResult(new HttpResponseMessage
        {
            Content = request.RequestUri!.AbsolutePath.StartsWith("/github/") ?
                new StreamContent(new PartialStream(data)) : new ByteArrayContent(data)
        });
    }
}
