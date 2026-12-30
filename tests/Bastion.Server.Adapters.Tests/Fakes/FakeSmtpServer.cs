using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace Bastion.Server.Adapters.Tests.Fakes;

public sealed class FakeSmtpServer : IDisposable
{
    private const int AnyFreePort = 0;
    private const string EndOfMessage = ".";
    private const string DataCommand = "DATA";
    private const string QuitCommand = "QUIT";
    private const string GreetingReply = "220 ready";
    private const string AcceptedReply = "250 ok";
    private const string SendMessageReply = "354 go ahead";
    private const string ClosingReply = "221 bye";

    private readonly TcpListener _listener;
    private readonly int _droppedConnections;

    public FakeSmtpServer(int droppedConnections)
    {
        _droppedConnections = droppedConnections;
        _listener = new TcpListener(IPAddress.Loopback, AnyFreePort);
        _listener.Start();
        var endPoint = (IPEndPoint)_listener.LocalEndpoint;
        Port = endPoint.Port;
    }

    public int Port { get; }

    public bool IsClosingAfterMessage { get; set; }

    public int ReceivedMessageCount { get; private set; }

    public async Task ServeOneMessage()
    {
        for (int connection = 0; connection < _droppedConnections; connection++)
        {
            using TcpClient droppedClient = await _listener.AcceptTcpClientAsync();
        }

        using TcpClient client = await _listener.AcceptTcpClientAsync();
        await using NetworkStream stream = client.GetStream();
        using var reader = new StreamReader(stream);
        await using var writer = new StreamWriter(stream);
        writer.AutoFlush = true;
        await writer.WriteLineAsync(GreetingReply);
        await AnswerCommands(reader, writer);
    }

    public void Dispose()
    {
        _listener.Dispose();
    }

    private async Task AnswerCommands(StreamReader reader, StreamWriter writer)
    {
        string command = await ReadLine(reader);
        while (command != QuitCommand)
        {
            if (command == DataCommand)
            {
                await writer.WriteLineAsync(SendMessageReply);
                await ReadMessage(reader);
                if (IsClosingAfterMessage)
                {
                    return;
                }
            }

            await writer.WriteLineAsync(AcceptedReply);
            command = await ReadLine(reader);
        }

        await writer.WriteLineAsync(ClosingReply);
    }

    private async Task ReadMessage(StreamReader reader)
    {
        string line = await ReadLine(reader);
        while (line != EndOfMessage)
        {
            line = await ReadLine(reader);
        }

        ReceivedMessageCount++;
    }

    private static async Task<string> ReadLine(StreamReader reader)
    {
        string? line = await reader.ReadLineAsync();
        return line ?? QuitCommand;
    }
}
