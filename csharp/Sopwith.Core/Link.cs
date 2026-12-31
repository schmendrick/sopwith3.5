// Sopwith 3.5, a C# port of Sopwith 3. GPL version 2 or later, see sopwith3/copying.txt.
// Copyright (C) 1984-2000 David L. Clark, 1999-2001 Andrew Jenner, 2001-2003 Jornand de Buisonjé

using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace Sopwith.Core;

/// <summary>
/// The connection between the computers of a game of several players. Only the keys travel: in every frame each player
/// sends theirs to the host, which sends the keys of all back to everybody. A player who does not answer is dropped, and
/// if the host is lost, each of the others goes on alone.
/// </summary>
public sealed class Link : IDisposable
{
    public const int Port = 3847;

    /// <summary>Says that both sides speak the same language. Change the last number with the rules or messages.</summary>
    static ReadOnlySpan<byte> Greeting => [(byte)'S', (byte)'O', (byte)'P', 1];

    static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    const Keys AllKeys = Keys.Accelerate | Keys.Brake | Keys.Climb | Keys.Descend | Keys.Flip | Keys.Fire | Keys.Bomb |
        Keys.GoHome | Keys.Break;

    /// <summary>The other end of a connection, and what has arrived from there.</summary>
    sealed class Peer
    {
        public readonly TcpClient Client;
        public readonly ConcurrentQueue<Keys[]> Received = new();
        public volatile bool Closed;
        public bool Dropped;

        public Peer(TcpClient client) => Client = client;

        public void Listen(int keysPerMessage) => new Thread(() =>
        {
            byte[] message = new byte[2 * keysPerMessage];
            try
            {
                NetworkStream stream = Client.GetStream();
                while (true)
                {
                    stream.ReadExactly(message);
                    Keys[] keys = new Keys[keysPerMessage];
                    for (int i = 0; i < keys.Length; ++i)
                        keys[i] = (Keys)BinaryPrimitives.ReadUInt16LittleEndian(message.AsSpan(2 * i));
                    Received.Enqueue(keys);
                }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException)
            {
                Closed = true;
            }
        }) { IsBackground = true }.Start();

        public void Send(ReadOnlySpan<Keys> keys)
        {
            byte[] message = new byte[2 * keys.Length];
            for (int i = 0; i < keys.Length; ++i)
                BinaryPrimitives.WriteUInt16LittleEndian(message.AsSpan(2 * i), (ushort)keys[i]);
            try
            {
                Client.GetStream().Write(message);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException)
            {
                Closed = true;
            }
        }
    }

    /// <summary>For the host, the other players by position, from 1. For the others, only the host.</summary>
    readonly Peer[] peers;

    readonly Stopwatch waiting = new();
    Keys own;

    Link(Peer[] peers, short seed, int level, Match match)
    {
        this.peers = peers;
        Seed = seed;
        Level = level;
        Match = match;
        foreach (Peer peer in peers)
            peer.Listen(IsHost ? 1 : match.Players);
    }

    public short Seed { get; }
    public int Level { get; }
    public Match Match { get; }
    bool IsHost => Match.Local == 0;

    /// <summary>Waits until <paramref name="others"/> players have joined.</summary>
    public static async Task<Link> HostAsync(TcpListener listener, int others, short seed, int level, int computers,
        CancellationToken cancel)
    {
        List<TcpClient> clients = [];
        try
        {
            while (clients.Count < others)
            {
                TcpClient client = await listener.AcceptTcpClientAsync(cancel);
                byte[] greeting = new byte[Greeting.Length];
                using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                limit.CancelAfter(Patience);
                try
                {
                    await client.GetStream().ReadExactlyAsync(greeting, limit.Token);
                }
                catch (Exception e) when (e is IOException or OperationCanceledException)
                {
                    cancel.ThrowIfCancellationRequested();
                    greeting[0] = 0;
                }
                // Something else that connects to this port is turned away.
                if (!Greeting.SequenceEqual(greeting))
                {
                    client.Dispose();
                    continue;
                }
                client.NoDelay = true;
                clients.Add(client);
            }

            for (int i = 0; i < clients.Count; ++i)
            {
                byte[] welcome = new byte[Greeting.Length + 7];
                Greeting.CopyTo(welcome);
                Span<byte> rest = welcome.AsSpan(Greeting.Length);
                BinaryPrimitives.WriteInt16LittleEndian(rest, seed);
                BinaryPrimitives.WriteUInt16LittleEndian(rest[2..], (ushort)Math.Min(level, ushort.MaxValue));
                rest[4] = (byte)(others + 1);
                rest[5] = (byte)(i + 1);
                rest[6] = (byte)Math.Min(computers, byte.MaxValue);
                await clients[i].GetStream().WriteAsync(welcome, cancel);
            }
            return new([.. clients.Select(c => new Peer(c))], seed, level, new(others + 1, 0, computers));
        }
        catch
        {
            clients.ForEach(c => c.Dispose());
            throw;
        }
    }

    /// <summary>Connects to a host, and waits until the game is complete.</summary>
    public static async Task<Link> JoinAsync(string host, int port, CancellationToken cancel)
    {
        TcpClient client = new();
        try
        {
            await client.ConnectAsync(host, port, cancel);
            client.NoDelay = true;
            NetworkStream stream = client.GetStream();
            await stream.WriteAsync(Greeting.ToArray(), cancel);
            byte[] welcome = new byte[Greeting.Length + 7];
            await stream.ReadExactlyAsync(welcome, cancel);
            if (!welcome.AsSpan().StartsWith(Greeting))
                throw new InvalidDataException("The host runs a different version of the game.");
            ReadOnlySpan<byte> rest = welcome.AsSpan(Greeting.Length);
            int players = rest[4], local = rest[5];
            if (players is < 2 or > Rules.MaxPlanes || local < 1 || local >= players)
                throw new InvalidDataException("The host sent nonsense.");
            return new([new Peer(client)], BinaryPrimitives.ReadInt16LittleEndian(rest),
                BinaryPrimitives.ReadUInt16LittleEndian(rest[2..]), new(players, local, rest[6]));
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>Sends the keys of this player for the next frame.</summary>
    public void Send(Keys keys)
    {
        own = keys & AllKeys;
        waiting.Restart();
        if (!IsHost && !peers[0].Closed)
            peers[0].Send([own]);
    }

    /// <summary>
    /// Fills in the keys of all players for the frame, by position. False if they have not all arrived yet.
    /// </summary>
    public bool TryReceive(Span<Keys> all) => IsHost ? CollectKeys(all) : ReceiveKeys(all);

    bool CollectKeys(Span<Keys> all)
    {
        bool tooLate = waiting.Elapsed > Patience;
        foreach (Peer peer in peers)
            if (!peer.Dropped && peer.Received.IsEmpty && !peer.Closed && !tooLate)
                return false;

        all.Clear();
        all[0] = own;
        for (int i = 0; i < peers.Length; ++i)
        {
            Peer peer = peers[i];
            if (peer.Dropped)
                continue;
            if (peer.Received.TryDequeue(out Keys[]? keys))
                all[i + 1] = keys[0] & AllKeys;
            else
            {
                all[i + 1] = Keys.Disconnect;
                peer.Dropped = true;
                peer.Client.Dispose();
            }
        }
        foreach (Peer peer in peers)
            if (!peer.Dropped)
                peer.Send(all[..Match.Players]);
        return true;
    }

    bool ReceiveKeys(Span<Keys> all)
    {
        Peer host = peers[0];
        if (!host.Dropped)
        {
            if (host.Received.TryDequeue(out Keys[]? keys))
            {
                keys.CopyTo(all);
                return true;
            }
            if (!host.Closed && waiting.Elapsed <= Patience)
                return false;
        }
        // Without the host, the others leave the game once, and this player goes on alone.
        all.Clear();
        if (!host.Dropped)
            all[..Match.Players].Fill(Keys.Disconnect);
        all[Match.Local] = own;
        host.Dropped = true;
        host.Client.Dispose();
        return true;
    }

    public void Dispose()
    {
        foreach (Peer peer in peers)
            peer.Client.Dispose();
    }
}
