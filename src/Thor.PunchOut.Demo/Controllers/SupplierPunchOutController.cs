using Microsoft.AspNetCore.Mvc;
using Thor.PunchOut.Demo.Models;
using Thor.PunchOut.Demo.Services;

namespace Thor.PunchOut.Demo.Controllers;

/// <summary>
/// 供应商端 PunchOut 端点：
/// 1. POST /api/supplier/punchout - 接收 PunchOutSetupRequest，验证身份后返回 PunchOutSetupResponse
/// 2. GET  /api/supplier/shop/{sessionId} - 模拟供应商购物页面
/// 3. POST /api/supplier/checkout/{sessionId} - 模拟结账，构建 PunchOutOrderMessage 发回买家
/// </summary>
[ApiController]
[Route("api/supplier")]
public class SupplierPunchOutController : ControllerBase
{
    private readonly PunchOutSessionStore _sessionStore;
    private readonly IConfiguration _config;
    private readonly ILogger<SupplierPunchOutController> _logger;

    public SupplierPunchOutController(
        PunchOutSessionStore sessionStore,
        IConfiguration config,
        ILogger<SupplierPunchOutController> logger)
    {
        _sessionStore = sessionStore;
        _config = config;
        _logger = logger;
    }

    /// <summary>
    /// 接收 PunchOutSetupRequest，验证 SharedSecret 后创建会话并返回 PunchOutSetupResponse
    /// </summary>
    [HttpPost("punchout")]
    [Produces("text/xml")]
    public async Task<IActionResult> HandlePunchOutSetupRequest()
    {
        CxmlDocument? cxml;
        try
        {
            using var reader = new StreamReader(Request.Body);
            var xml = await reader.ReadToEndAsync();
            _logger.LogDebug("Received POSR XML:\n{Xml}", xml);
            cxml = CxmlSerializer.Deserialize(xml);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse PunchOutSetupRequest");
            var errResp = CxmlMessageBuilder.BuildErrorResponse("400", "Invalid cXML format");
            return Content(CxmlSerializer.Serialize(errResp), "text/xml");
        }

        if (cxml?.Request?.PunchOutSetupRequest is null)
        {
            var errResp = CxmlMessageBuilder.BuildErrorResponse("400", "Missing PunchOutSetupRequest");
            return Content(CxmlSerializer.Serialize(errResp), "text/xml");
        }

        var posr = cxml.Request.PunchOutSetupRequest;
        var senderSecret = cxml.Header?.Sender.Credential.SharedSecret;
        var expectedSecret = _config["PunchOut:SharedSecret"] ?? "demo-secret";

        if (senderSecret != expectedSecret)
        {
            _logger.LogWarning("SharedSecret mismatch from {BuyerAnid}", cxml.Header?.From.Credential.Identity);
            var errResp = CxmlMessageBuilder.BuildErrorResponse("401", "Authentication failed - invalid SharedSecret");
            return Content(CxmlSerializer.Serialize(errResp), "text/xml");
        }

        var buyerAnid = cxml.Header?.From.Credential.Identity ?? "unknown";
        var buyerCookie = posr.BuyerCookie;
        var browserFormPostUrl = posr.BrowserFormPost?.Url ?? string.Empty;

        var session = _sessionStore.CreateSession(buyerAnid, buyerCookie, browserFormPostUrl);

        _logger.LogInformation(
            "PunchOut session created: {SessionId} for buyer {BuyerAnid}, cookie={BuyerCookie}",
            session.SessionId, buyerAnid, buyerCookie);

        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var startPageUrl = $"{baseUrl}/api/supplier/shop/{session.SessionId}";

        var response = CxmlMessageBuilder.BuildPunchOutSetupResponse(startPageUrl);
        return Content(CxmlSerializer.Serialize(response), "text/xml");
    }

    /// <summary>
    /// 模拟供应商购物页面 - 返回 HTML 供用户选择商品
    /// </summary>
    [HttpGet("shop/{sessionId}")]
    [Produces("text/html")]
    public IActionResult ShopPage(string sessionId)
    {
        var session = _sessionStore.GetSession(sessionId);
        if (session is null)
            return NotFound("Session not found or expired");

        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var html = GenerateShopPageHtml(sessionId, baseUrl);
        return Content(html, "text/html");
    }

    /// <summary>
    /// 结账端点 - 根据购物车内容构建 PunchOutOrderMessage 并发回买家系统
    /// </summary>
    [HttpPost("checkout/{sessionId}")]
    public async Task<IActionResult> Checkout(string sessionId, [FromBody] CheckoutRequest request)
    {
        var session = _sessionStore.GetSession(sessionId);
        if (session is null)
            return NotFound(new { error = "Session not found or expired" });

        var supplierAnid = _config["PunchOut:SupplierAnid"] ?? "AN01234567891";

        var cartItems = request.Items.Select(i => new CartItem
        {
            PartId = i.PartId,
            AuxiliaryId = i.AuxiliaryId,
            Description = i.Description,
            UnitPrice = i.UnitPrice,
            Quantity = i.Quantity,
            UnitOfMeasure = i.UnitOfMeasure ?? "EA",
            ClassificationCode = i.ClassificationCode ?? "44121704",
        }).ToList();

        var poom = CxmlMessageBuilder.BuildPunchOutOrderMessage(
            supplierAnid, session.BuyerAnid, session.BuyerCookie, cartItems);

        var poomXml = CxmlSerializer.Serialize(poom);

        _logger.LogInformation(
            "PunchOutOrderMessage built for session {SessionId}, {ItemCount} items, posting to {Url}",
            sessionId, cartItems.Count, session.BrowserFormPostUrl);

        if (!string.IsNullOrEmpty(session.BrowserFormPostUrl)
            && session.BrowserFormPostUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using var httpClient = new HttpClient();
                var content = new StringContent(poomXml, System.Text.Encoding.UTF8, "text/xml");
                var postResult = await httpClient.PostAsync(session.BrowserFormPostUrl, content);
                _logger.LogInformation("POOM posted to buyer, status: {StatusCode}", postResult.StatusCode);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to post POOM to buyer's BrowserFormPost URL");
            }
        }

        _sessionStore.RemoveSession(sessionId);

        return Ok(new
        {
            message = "Checkout completed, PunchOutOrderMessage sent",
            poomXml,
            buyerCookie = session.BuyerCookie,
            totalItems = cartItems.Count,
        });
    }

    /// <summary>
    /// 获取所有活跃会话（调试用）
    /// </summary>
    [HttpGet("sessions")]
    public IActionResult GetSessions()
    {
        return Ok(_sessionStore.GetAllSessions());
    }

    private static string GenerateShopPageHtml(string sessionId, string baseUrl)
    {
        return $$"""
        <!DOCTYPE html>
        <html lang="zh-CN">
        <head>
            <meta charset="utf-8"/>
            <meta name="viewport" content="width=device-width, initial-scale=1"/>
            <title>供应商购物页面 - PunchOut Demo</title>
            <style>
                * { box-sizing: border-box; margin: 0; padding: 0; }
                body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; background: #f0f2f5; color: #333; }
                .header { background: linear-gradient(135deg, #1a73e8, #0d47a1); color: white; padding: 20px 40px; }
                .header h1 { font-size: 24px; }
                .header p { opacity: 0.85; margin-top: 4px; }
                .container { max-width: 960px; margin: 30px auto; padding: 0 20px; }
                .product-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(280px, 1fr)); gap: 20px; }
                .product-card { background: white; border-radius: 12px; padding: 24px; box-shadow: 0 2px 8px rgba(0,0,0,0.08); transition: transform 0.2s; }
                .product-card:hover { transform: translateY(-2px); box-shadow: 0 4px 16px rgba(0,0,0,0.12); }
                .product-card h3 { color: #1a73e8; margin-bottom: 8px; }
                .product-card .price { font-size: 22px; font-weight: 700; color: #d32f2f; margin: 12px 0; }
                .product-card .meta { color: #666; font-size: 14px; margin-bottom: 16px; }
                .qty-control { display: flex; align-items: center; gap: 8px; margin-bottom: 16px; }
                .qty-control button { width: 32px; height: 32px; border: 1px solid #ddd; background: #f5f5f5; border-radius: 6px; cursor: pointer; font-size: 16px; }
                .qty-control input { width: 50px; text-align: center; border: 1px solid #ddd; border-radius: 6px; height: 32px; }
                .btn { padding: 10px 20px; border: none; border-radius: 8px; cursor: pointer; font-size: 14px; font-weight: 600; transition: background 0.2s; }
                .btn-add { background: #1a73e8; color: white; width: 100%; }
                .btn-add:hover { background: #1557b0; }
                .btn-checkout { background: #d32f2f; color: white; font-size: 16px; padding: 14px 40px; }
                .btn-checkout:hover { background: #b71c1c; }
                .cart-section { background: white; border-radius: 12px; padding: 24px; margin-top: 30px; box-shadow: 0 2px 8px rgba(0,0,0,0.08); }
                .cart-section h2 { margin-bottom: 16px; color: #333; }
                .cart-empty { color: #999; text-align: center; padding: 20px; }
                .cart-item { display: flex; justify-content: space-between; align-items: center; padding: 12px 0; border-bottom: 1px solid #eee; }
                .cart-total { text-align: right; font-size: 20px; font-weight: 700; margin-top: 16px; color: #d32f2f; }
                .cart-actions { text-align: right; margin-top: 20px; }
                .badge { background: #d32f2f; color: white; border-radius: 50%; width: 22px; height: 22px; display: inline-flex; align-items: center; justify-content: center; font-size: 12px; margin-left: 8px; }
                .info-bar { background: #e8f5e9; border-left: 4px solid #4caf50; padding: 12px 16px; margin-bottom: 24px; border-radius: 4px; font-size: 14px; }
            </style>
        </head>
        <body>
            <div class="header">
                <h1>🛒 Supplier PunchOut Store</h1>
                <p>Session ID: {{sessionId}} | PunchOut Demo - 联调测试商店</p>
            </div>
            <div class="container">
                <div class="info-bar">
                    ✅ PunchOut 会话已建立。浏览商品并添加到购物车，然后点击"结账并返回"将购物车发送回买家系统。
                </div>
                <div class="product-grid" id="products"></div>
                <div class="cart-section">
                    <h2>🛍️ 购物车 <span class="badge" id="cartCount">0</span></h2>
                    <div id="cartItems"><div class="cart-empty">购物车为空</div></div>
                    <div class="cart-total" id="cartTotal" style="display:none;">合计: $<span id="totalAmount">0.00</span></div>
                    <div class="cart-actions">
                        <button class="btn btn-checkout" id="checkoutBtn" style="display:none;" onclick="checkout()">
                            📦 结账并返回买家系统
                        </button>
                    </div>
                </div>
            </div>
            <script>
                const sessionId = '{{sessionId}}';
                const baseUrl = '{{baseUrl}}';
                const products = [
                    { partId: 'PEN-001', name: 'Blue Ballpoint Pen - Gold', price: 16.99, uom: 'EA', code: '44121704', desc: 'Blue Ballpoint Pen - Gold Edition' },
                    { partId: 'NB-002', name: 'A4 Notebook 200 Pages', price: 8.50, uom: 'EA', code: '14111514', desc: 'Premium A4 Notebook, 200 pages, lined' },
                    { partId: 'USB-003', name: 'USB-C Hub 7-in-1', price: 45.00, uom: 'EA', code: '43201404', desc: 'USB-C Hub with HDMI, USB3.0, SD Card' },
                    { partId: 'KB-004', name: 'Mechanical Keyboard', price: 89.99, uom: 'EA', code: '43211706', desc: 'Wireless Mechanical Keyboard, Cherry MX' },
                    { partId: 'MS-005', name: 'Wireless Ergonomic Mouse', price: 35.50, uom: 'EA', code: '43211708', desc: 'Ergonomic wireless mouse, 2.4GHz' },
                    { partId: 'HD-006', name: 'Headset with Microphone', price: 62.00, uom: 'EA', code: '43191501', desc: 'USB Headset with noise-cancelling mic' },
                ];
                let cart = [];

                function renderProducts() {
                    const grid = document.getElementById('products');
                    grid.innerHTML = products.map(p => `
                        <div class="product-card">
                            <h3>${p.name}</h3>
                            <div class="meta">SKU: ${p.partId} | UNSPSC: ${p.code}</div>
                            <div class="price">$${p.price.toFixed(2)} / ${p.uom}</div>
                            <div class="qty-control">
                                <span>数量:</span>
                                <button onclick="changeQty('${p.partId}', -1)">−</button>
                                <input type="number" id="qty-${p.partId}" value="1" min="1" max="99"/>
                                <button onclick="changeQty('${p.partId}', 1)">+</button>
                            </div>
                            <button class="btn btn-add" onclick="addToCart('${p.partId}')">加入购物车</button>
                        </div>
                    `).join('');
                }

                function changeQty(partId, delta) {
                    const input = document.getElementById('qty-' + partId);
                    input.value = Math.max(1, Math.min(99, parseInt(input.value || 1) + delta));
                }

                function addToCart(partId) {
                    const product = products.find(p => p.partId === partId);
                    const qty = parseInt(document.getElementById('qty-' + partId).value || 1);
                    const existing = cart.find(c => c.partId === partId);
                    if (existing) { existing.quantity += qty; }
                    else { cart.push({ ...product, quantity: qty }); }
                    renderCart();
                }

                function removeFromCart(partId) {
                    cart = cart.filter(c => c.partId !== partId);
                    renderCart();
                }

                function renderCart() {
                    const container = document.getElementById('cartItems');
                    const countEl = document.getElementById('cartCount');
                    const totalEl = document.getElementById('cartTotal');
                    const checkoutBtn = document.getElementById('checkoutBtn');
                    if (cart.length === 0) {
                        container.innerHTML = '<div class="cart-empty">购物车为空</div>';
                        countEl.textContent = '0';
                        totalEl.style.display = 'none';
                        checkoutBtn.style.display = 'none';
                        return;
                    }
                    countEl.textContent = cart.reduce((s, c) => s + c.quantity, 0);
                    const total = cart.reduce((s, c) => s + c.price * c.quantity, 0);
                    container.innerHTML = cart.map(c => `
                        <div class="cart-item">
                            <div><strong>${c.name}</strong> × ${c.quantity}</div>
                            <div>
                                $${(c.price * c.quantity).toFixed(2)}
                                <button style="margin-left:8px;cursor:pointer;color:#d32f2f;border:none;background:none;" onclick="removeFromCart('${c.partId}')">✕</button>
                            </div>
                        </div>
                    `).join('');
                    document.getElementById('totalAmount').textContent = total.toFixed(2);
                    totalEl.style.display = 'block';
                    checkoutBtn.style.display = 'inline-block';
                }

                async function checkout() {
                    if (cart.length === 0) return;
                    const items = cart.map(c => ({
                        partId: c.partId,
                        description: c.desc,
                        unitPrice: c.price,
                        quantity: c.quantity,
                        unitOfMeasure: c.uom,
                        classificationCode: c.code,
                    }));
                    try {
                        const resp = await fetch(`${baseUrl}/api/supplier/checkout/${sessionId}`, {
                            method: 'POST',
                            headers: { 'Content-Type': 'application/json' },
                            body: JSON.stringify({ items }),
                        });
                        const result = await resp.json();
                        alert('✅ 结账成功！PunchOutOrderMessage 已发送至买家系统。\n\n购物车已清空。');
                        cart = [];
                        renderCart();
                        console.log('POOM XML:', result.poomXml);
                    } catch (e) {
                        alert('❌ 结账失败: ' + e.message);
                    }
                }

                renderProducts();
            </script>
        </body>
        </html>
        """;
    }
}

public class CheckoutRequest
{
    public List<CheckoutItem> Items { get; set; } = [];
}

public class CheckoutItem
{
    public string PartId { get; set; } = string.Empty;
    public string? AuxiliaryId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; } = 1;
    public string? UnitOfMeasure { get; set; }
    public string? ClassificationCode { get; set; }
}
