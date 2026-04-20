using System.Collections.Concurrent;

namespace Thor.PunchOut.Demo.Services;

/// <summary>
/// PunchOut 会话管理，存储买家建立的 PunchOut 会话信息。
/// 生产环境应替换为 Redis 等分布式存储。
/// </summary>
public class PunchOutSessionStore
{
    private readonly ConcurrentDictionary<string, PunchOutSession> _sessions = new();

    public PunchOutSession CreateSession(string buyerAnid, string buyerCookie, string browserFormPostUrl)
    {
        var session = new PunchOutSession
        {
            SessionId = Guid.NewGuid().ToString("N"),
            BuyerAnid = buyerAnid,
            BuyerCookie = buyerCookie,
            BrowserFormPostUrl = browserFormPostUrl,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        _sessions[session.SessionId] = session;
        return session;
    }

    public PunchOutSession? GetSession(string sessionId)
    {
        _sessions.TryGetValue(sessionId, out var session);
        return session;
    }

    public bool RemoveSession(string sessionId)
    {
        return _sessions.TryRemove(sessionId, out _);
    }

    public IReadOnlyCollection<PunchOutSession> GetAllSessions()
    {
        return _sessions.Values.ToList().AsReadOnly();
    }
}

public class PunchOutSession
{
    public string SessionId { get; set; } = string.Empty;
    public string BuyerAnid { get; set; } = string.Empty;
    public string BuyerCookie { get; set; } = string.Empty;
    public string BrowserFormPostUrl { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}
