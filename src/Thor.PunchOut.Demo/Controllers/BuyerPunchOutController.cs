using System.Collections.Concurrent;
using Microsoft.AspNetCore.Mvc;
using Thor.PunchOut.Demo.Models;
using Thor.PunchOut.Demo.Services;

namespace Thor.PunchOut.Demo.Controllers;

/// <summary>
/// 买家端模拟端点：
/// 1. POST /api/buyer/initiate - 发起 PunchOutSetupRequest 到供应商
/// 2. POST /api/buyer/receive-order - 接收供应商返回的 PunchOutOrderMessage
/// 3. GET  /api/buyer/orders - 查看已接收的订单消息
/// 4. GET  /api/buyer/test-page - 提供可视化联调测试页面
/// </summary>
[ApiController]
[Route("api/buyer")]
public class BuyerPunchOutController : ControllerBase
{
    private static readonly ConcurrentBag<ReceivedOrder> ReceivedOrders = [];

    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<BuyerPunchOutController> _logger;

    public BuyerPunchOutController(
        IConfiguration config,
        IHttpClientFactory httpClientFactory,
        ILogger<BuyerPunchOutController> logger)
    {
        _config = config;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    /// <summary>
    /// 发起 PunchOut 会话 - 构建 PunchOutSetupRequest 并发送到供应商的 PunchOut URL
    /// </summary>
    [HttpPost("initiate")]
    public async Task<IActionResult> InitiatePunchOut([FromBody] InitiateRequest? request = null)
    {
        var buyerAnid = request?.BuyerAnid ?? _config["PunchOut:BuyerAnid"] ?? "AN01999999999-T";
        var supplierAnid = request?.SupplierAnid ?? _config["PunchOut:SupplierAnid"] ?? "AN01234567891";
        var sharedSecret = request?.SharedSecret ?? _config["PunchOut:SharedSecret"] ?? "demo-secret";
        var supplierPunchOutUrl = request?.SupplierPunchOutUrl
            ?? _config["PunchOut:SupplierPunchOutUrl"]
            ?? $"{Request.Scheme}://{Request.Host}/api/supplier/punchout";

        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var browserFormPostUrl = $"{baseUrl}/api/buyer/receive-order";
        var buyerCookie = $"COOKIE-{Guid.NewGuid():N}".Substring(0, 20);

        var posrDoc = CxmlMessageBuilder.BuildPunchOutSetupRequest(
            buyerAnid, supplierAnid, sharedSecret,
            buyerCookie, browserFormPostUrl, supplierPunchOutUrl,
            request?.UserEmail, request?.CostCenter);

        var posrXml = CxmlSerializer.Serialize(posrDoc);

        _logger.LogInformation(
            "Sending PunchOutSetupRequest to {Url}, buyer={BuyerAnid}",
            supplierPunchOutUrl, buyerAnid);

        try
        {
            var httpClient = _httpClientFactory.CreateClient();
            var content = new StringContent(posrXml, System.Text.Encoding.UTF8, "text/xml");
            var httpResponse = await httpClient.PostAsync(supplierPunchOutUrl, content);
            var responseXml = await httpResponse.Content.ReadAsStringAsync();

            _logger.LogInformation("Received PunchOutSetupResponse, status: {StatusCode}", httpResponse.StatusCode);

            var responseDoc = CxmlSerializer.Deserialize(responseXml);
            var startPageUrl = responseDoc?.Response?.PunchOutSetupResponse?.StartPage?.Url;
            var statusCode = responseDoc?.Response?.Status.Code;
            var statusText = responseDoc?.Response?.Status.Text;

            return Ok(new
            {
                success = statusCode == "200",
                statusCode,
                statusText,
                startPageUrl,
                buyerCookie,
                requestXml = posrXml,
                responseXml,
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send PunchOutSetupRequest");
            return StatusCode(502, new
            {
                success = false,
                error = ex.Message,
                requestXml = posrXml,
            });
        }
    }

    /// <summary>
    /// 接收供应商发回的 PunchOutOrderMessage（BrowserFormPost 回调地址）
    /// </summary>
    [HttpPost("receive-order")]
    public async Task<IActionResult> ReceiveOrder()
    {
        CxmlDocument? cxml;
        try
        {
            using var reader = new StreamReader(Request.Body);
            var xml = await reader.ReadToEndAsync();
            _logger.LogDebug("Received POOM XML:\n{Xml}", xml);
            cxml = CxmlSerializer.Deserialize(xml);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse PunchOutOrderMessage");
            return BadRequest("Invalid cXML");
        }

        var poom = cxml?.Message?.PunchOutOrderMessage;
        if (poom is null)
        {
            return BadRequest("Missing PunchOutOrderMessage");
        }

        var order = new ReceivedOrder
        {
            ReceivedAt = DateTimeOffset.UtcNow,
            BuyerCookie = poom.BuyerCookie,
            SupplierAnid = cxml!.Header?.From.Credential.Identity ?? "unknown",
            TotalAmount = poom.Header?.Total?.Value?.Amount ?? "0",
            Currency = poom.Header?.Total?.Value?.Currency ?? "USD",
            Items = poom.Items.Select(i => new OrderItem
            {
                PartId = i.ItemId?.SupplierPartId ?? "",
                Description = i.ItemDetail?.Description?.Value ?? "",
                UnitPrice = i.ItemDetail?.UnitPrice?.Value?.Amount ?? "0",
                Quantity = i.Quantity,
                UnitOfMeasure = i.ItemDetail?.UnitOfMeasure ?? "EA",
            }).ToList(),
        };

        ReceivedOrders.Add(order);

        _logger.LogInformation(
            "Received PunchOutOrderMessage: cookie={Cookie}, items={Count}, total={Total} {Currency}",
            order.BuyerCookie, order.Items.Count, order.TotalAmount, order.Currency);

        return Ok("PunchOutOrderMessage received");
    }

    /// <summary>
    /// 查看已接收的 PunchOutOrderMessage 列表
    /// </summary>
    [HttpGet("orders")]
    public IActionResult GetOrders()
    {
        return Ok(ReceivedOrders.OrderByDescending(o => o.ReceivedAt));
    }

    /// <summary>
    /// 联调测试页面 - 可视化发起 PunchOut 并查看结果
    /// </summary>
    [HttpGet("test-page")]
    [Produces("text/html")]
    public IActionResult TestPage()
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var html = GenerateTestPageHtml(baseUrl);
        return Content(html, "text/html");
    }

    private static string GenerateTestPageHtml(string baseUrl)
    {
        return $$"""
        <!DOCTYPE html>
        <html lang="zh-CN">
        <head>
            <meta charset="utf-8"/>
            <meta name="viewport" content="width=device-width, initial-scale=1"/>
            <title>PunchOut 联调测试 - Buyer Side</title>
            <style>
                * { box-sizing: border-box; margin: 0; padding: 0; }
                body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #f5f5f5; color: #333; }
                .header { background: linear-gradient(135deg, #2e7d32, #1b5e20); color: white; padding: 24px 40px; }
                .header h1 { font-size: 28px; }
                .header p { opacity: 0.85; margin-top: 6px; }
                .container { max-width: 1100px; margin: 30px auto; padding: 0 20px; }
                .card { background: white; border-radius: 12px; padding: 28px; margin-bottom: 24px; box-shadow: 0 2px 8px rgba(0,0,0,0.06); }
                .card h2 { color: #2e7d32; margin-bottom: 16px; font-size: 20px; }
                .form-group { margin-bottom: 16px; }
                .form-group label { display: block; font-weight: 600; margin-bottom: 6px; font-size: 14px; }
                .form-group input { width: 100%; padding: 10px 14px; border: 1px solid #ddd; border-radius: 8px; font-size: 14px; }
                .form-group input:focus { outline: none; border-color: #2e7d32; box-shadow: 0 0 0 2px rgba(46,125,50,0.2); }
                .form-row { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; }
                .btn { padding: 12px 28px; border: none; border-radius: 8px; cursor: pointer; font-size: 15px; font-weight: 600; transition: all 0.2s; }
                .btn-primary { background: #2e7d32; color: white; }
                .btn-primary:hover { background: #1b5e20; }
                .btn-primary:disabled { background: #ccc; cursor: not-allowed; }
                .btn-open { background: #1a73e8; color: white; margin-left: 12px; }
                .btn-open:hover { background: #1557b0; }
                .btn-refresh { background: #f57c00; color: white; }
                .btn-refresh:hover { background: #e65100; }
                .result { margin-top: 20px; }
                .result-success { background: #e8f5e9; border-left: 4px solid #4caf50; padding: 16px; border-radius: 4px; }
                .result-error { background: #fbe9e7; border-left: 4px solid #d32f2f; padding: 16px; border-radius: 4px; }
                .xml-block { background: #263238; color: #a5d6a7; padding: 16px; border-radius: 8px; overflow-x: auto; white-space: pre-wrap; font-family: 'Fira Code', 'Consolas', monospace; font-size: 13px; max-height: 400px; overflow-y: auto; margin-top: 12px; }
                .tabs { display: flex; gap: 0; margin-bottom: -1px; position: relative; z-index: 1; }
                .tab { padding: 10px 20px; cursor: pointer; border: 1px solid #ddd; border-bottom: none; border-radius: 8px 8px 0 0; background: #f5f5f5; font-weight: 600; }
                .tab.active { background: white; border-bottom: 1px solid white; color: #2e7d32; }
                .tab-content { display: none; }
                .tab-content.active { display: block; }
                .order-card { border: 1px solid #e0e0e0; border-radius: 8px; padding: 16px; margin-bottom: 12px; }
                .order-card .header-info { display: flex; justify-content: space-between; margin-bottom: 8px; }
                .order-item { padding: 6px 0; border-bottom: 1px solid #f0f0f0; font-size: 14px; display: flex; justify-content: space-between; }
                .flow-diagram { background: #fafafa; border-radius: 8px; padding: 20px; text-align: center; }
                .flow-step { display: inline-block; padding: 8px 16px; background: #e3f2fd; border-radius: 6px; margin: 4px; font-size: 13px; }
                .flow-arrow { display: inline-block; margin: 0 4px; color: #666; font-size: 18px; }
                .status-badge { display: inline-block; padding: 4px 10px; border-radius: 12px; font-size: 12px; font-weight: 600; }
                .status-ok { background: #e8f5e9; color: #2e7d32; }
                .status-fail { background: #fbe9e7; color: #d32f2f; }
            </style>
        </head>
        <body>
            <div class="header">
                <h1>🔗 SAP Ariba PunchOut cXML 联调测试</h1>
                <p>模拟买家端发起 PunchOut 会话，测试完整的 cXML 消息流</p>
            </div>
            <div class="container">
                <div class="card">
                    <h2>📋 cXML PunchOut 消息流</h2>
                    <div class="flow-diagram">
                        <span class="flow-step">🏢 买家系统</span>
                        <span class="flow-arrow">→</span>
                        <span class="flow-step">📄 PunchOutSetupRequest</span>
                        <span class="flow-arrow">→</span>
                        <span class="flow-step">🏪 供应商系统</span>
                        <span class="flow-arrow">→</span>
                        <span class="flow-step">📄 PunchOutSetupResponse (URL)</span>
                        <span class="flow-arrow">→</span>
                        <span class="flow-step">🛒 用户购物</span>
                        <span class="flow-arrow">→</span>
                        <span class="flow-step">📄 PunchOutOrderMessage</span>
                        <span class="flow-arrow">→</span>
                        <span class="flow-step">🏢 买家系统</span>
                    </div>
                </div>

                <div class="card">
                    <h2>⚡ 发起 PunchOut 会话</h2>
                    <div class="form-row">
                        <div class="form-group">
                            <label>买家 ANID (From)</label>
                            <input type="text" id="buyerAnid" value="AN01999999999-T" placeholder="例: AN01999999999-T"/>
                        </div>
                        <div class="form-group">
                            <label>供应商 ANID (To)</label>
                            <input type="text" id="supplierAnid" value="AN01234567891" placeholder="例: AN01234567891"/>
                        </div>
                    </div>
                    <div class="form-row">
                        <div class="form-group">
                            <label>SharedSecret (认证密码)</label>
                            <input type="text" id="sharedSecret" value="demo-secret" placeholder="供应商配置的共享密钥"/>
                        </div>
                        <div class="form-group">
                            <label>供应商 PunchOut URL</label>
                            <input type="text" id="supplierUrl" value="{{baseUrl}}/api/supplier/punchout" placeholder="供应商的 PunchOut 接入地址"/>
                        </div>
                    </div>
                    <div class="form-row">
                        <div class="form-group">
                            <label>用户邮箱 (可选)</label>
                            <input type="text" id="userEmail" value="tester@buyer.com" placeholder="buyer_user@company.com"/>
                        </div>
                        <div class="form-group">
                            <label>成本中心 (可选)</label>
                            <input type="text" id="costCenter" value="928" placeholder="成本中心编号"/>
                        </div>
                    </div>
                    <button class="btn btn-primary" id="initiateBtn" onclick="initiatePunchOut()">🚀 发起 PunchOut 会话</button>
                    <div class="result" id="result" style="display:none;"></div>
                </div>

                <div class="card">
                    <div class="tabs">
                        <div class="tab active" onclick="switchTab('requestTab', this)">📤 发送的请求 (POSR)</div>
                        <div class="tab" onclick="switchTab('responseTab', this)">📥 收到的响应</div>
                        <div class="tab" onclick="switchTab('ordersTab', this)">🛒 收到的订单 (POOM)</div>
                    </div>
                    <div id="requestTab" class="tab-content active">
                        <div class="xml-block" id="requestXml">尚未发起请求</div>
                    </div>
                    <div id="responseTab" class="tab-content">
                        <div class="xml-block" id="responseXml">尚未收到响应</div>
                    </div>
                    <div id="ordersTab" class="tab-content">
                        <div style="margin-bottom:12px;">
                            <button class="btn btn-refresh" onclick="refreshOrders()">🔄 刷新订单列表</button>
                        </div>
                        <div id="ordersList"><div style="color:#999;text-align:center;padding:20px;">暂无订单</div></div>
                    </div>
                </div>
            </div>
            <script>
                const baseUrl = '{{baseUrl}}';

                function switchTab(tabId, el) {
                    document.querySelectorAll('.tab-content').forEach(t => t.classList.remove('active'));
                    document.querySelectorAll('.tab').forEach(t => t.classList.remove('active'));
                    document.getElementById(tabId).classList.add('active');
                    el.classList.add('active');
                }

                function escapeHtml(str) {
                    return str.replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;');
                }

                async function initiatePunchOut() {
                    const btn = document.getElementById('initiateBtn');
                    btn.disabled = true;
                    btn.textContent = '⏳ 发送中...';

                    const body = {
                        buyerAnid: document.getElementById('buyerAnid').value,
                        supplierAnid: document.getElementById('supplierAnid').value,
                        sharedSecret: document.getElementById('sharedSecret').value,
                        supplierPunchOutUrl: document.getElementById('supplierUrl').value,
                        userEmail: document.getElementById('userEmail').value || null,
                        costCenter: document.getElementById('costCenter').value || null,
                    };

                    try {
                        const resp = await fetch(`${baseUrl}/api/buyer/initiate`, {
                            method: 'POST',
                            headers: { 'Content-Type': 'application/json' },
                            body: JSON.stringify(body),
                        });
                        const data = await resp.json();
                        const resultDiv = document.getElementById('result');
                        resultDiv.style.display = 'block';

                        if (data.success) {
                            resultDiv.innerHTML = `
                                <div class="result-success">
                                    <strong>✅ PunchOut 会话建立成功!</strong>
                                    <br/>状态: <span class="status-badge status-ok">${data.statusCode} ${data.statusText}</span>
                                    <br/>购物页面: <a href="${data.startPageUrl}" target="_blank">${data.startPageUrl}</a>
                                    <br/>BuyerCookie: <code>${data.buyerCookie}</code>
                                    <br/><br/>
                                    <button class="btn btn-open" onclick="window.open('${data.startPageUrl}', '_blank')">🛒 打开购物页面</button>
                                </div>
                            `;
                        } else {
                            resultDiv.innerHTML = `
                                <div class="result-error">
                                    <strong>❌ PunchOut 会话建立失败</strong>
                                    <br/>状态: <span class="status-badge status-fail">${data.statusCode || 'N/A'} ${data.statusText || data.error || ''}</span>
                                </div>
                            `;
                        }

                        document.getElementById('requestXml').innerHTML = escapeHtml(data.requestXml || '');
                        document.getElementById('responseXml').innerHTML = escapeHtml(data.responseXml || '');
                    } catch (e) {
                        document.getElementById('result').style.display = 'block';
                        document.getElementById('result').innerHTML = `<div class="result-error">❌ 请求失败: ${e.message}</div>`;
                    } finally {
                        btn.disabled = false;
                        btn.textContent = '🚀 发起 PunchOut 会话';
                    }
                }

                async function refreshOrders() {
                    try {
                        const resp = await fetch(`${baseUrl}/api/buyer/orders`);
                        const orders = await resp.json();
                        const container = document.getElementById('ordersList');
                        if (!orders.length) {
                            container.innerHTML = '<div style="color:#999;text-align:center;padding:20px;">暂无订单 - 请先在供应商购物页面完成结账</div>';
                            return;
                        }
                        container.innerHTML = orders.map(o => `
                            <div class="order-card">
                                <div class="header-info">
                                    <div><strong>BuyerCookie:</strong> ${o.buyerCookie}</div>
                                    <div><strong>合计:</strong> $${o.totalAmount} ${o.currency}</div>
                                </div>
                                <div style="font-size:13px;color:#666;margin-bottom:8px;">
                                    供应商: ${o.supplierAnid} | 接收时间: ${new Date(o.receivedAt).toLocaleString()}
                                </div>
                                ${o.items.map(i => `
                                    <div class="order-item">
                                        <span>${i.partId} - ${i.description} × ${i.quantity} ${i.unitOfMeasure}</span>
                                        <span>$${i.unitPrice}</span>
                                    </div>
                                `).join('')}
                            </div>
                        `).join('');
                    } catch (e) {
                        console.error(e);
                    }
                }
            </script>
        </body>
        </html>
        """;
    }
}

public class InitiateRequest
{
    public string? BuyerAnid { get; set; }
    public string? SupplierAnid { get; set; }
    public string? SharedSecret { get; set; }
    public string? SupplierPunchOutUrl { get; set; }
    public string? UserEmail { get; set; }
    public string? CostCenter { get; set; }
}

public class ReceivedOrder
{
    public DateTimeOffset ReceivedAt { get; set; }
    public string BuyerCookie { get; set; } = string.Empty;
    public string SupplierAnid { get; set; } = string.Empty;
    public string TotalAmount { get; set; } = "0";
    public string Currency { get; set; } = "USD";
    public List<OrderItem> Items { get; set; } = [];
}

public class OrderItem
{
    public string PartId { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string UnitPrice { get; set; } = "0";
    public string Quantity { get; set; } = "1";
    public string UnitOfMeasure { get; set; } = "EA";
}
