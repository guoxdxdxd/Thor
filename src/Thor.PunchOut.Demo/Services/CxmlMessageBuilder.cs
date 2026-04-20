using Thor.PunchOut.Demo.Models;

namespace Thor.PunchOut.Demo.Services;

/// <summary>
/// 便捷工厂，用于构建各种 cXML 消息
/// </summary>
public static class CxmlMessageBuilder
{
    /// <summary>
    /// 构建 PunchOutSetupRequest（买家 → SAP Business Network → 供应商）
    /// </summary>
    public static CxmlDocument BuildPunchOutSetupRequest(
        string buyerAnid,
        string supplierAnid,
        string sharedSecret,
        string buyerCookie,
        string browserFormPostUrl,
        string supplierPunchOutUrl,
        string? userEmail = null,
        string? costCenter = null)
    {
        var doc = new CxmlDocument
        {
            PayloadId = $"{Guid.NewGuid():N}@punchout-demo",
            Timestamp = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:sszzz"),
            Header = new CxmlHeader
            {
                From = new CxmlParty
                {
                    Credential = new CxmlCredential
                    {
                        Domain = "NetworkID",
                        Identity = buyerAnid,
                    },
                },
                To = new CxmlParty
                {
                    Credential = new CxmlCredential
                    {
                        Domain = "NetworkID",
                        Identity = supplierAnid,
                    },
                },
                Sender = new CxmlSender
                {
                    Credential = new CxmlCredential
                    {
                        Domain = "AribaNetworkUserId",
                        Identity = "sysadmin@ariba.com",
                        SharedSecret = sharedSecret,
                    },
                    UserAgent = "Thor PunchOut Demo Buyer",
                },
            },
            Request = new CxmlRequest
            {
                PunchOutSetupRequest = new PunchOutSetupRequest
                {
                    Operation = "create",
                    BuyerCookie = buyerCookie,
                    BrowserFormPost = new BrowserFormPost { Url = browserFormPostUrl },
                    SupplierSetup = new SupplierSetup { Url = supplierPunchOutUrl },
                    ShipTo = new ShipTo
                    {
                        Address = new Address
                        {
                            AddressId = "001",
                            Name = "Demo Buyer",
                            PostalAddress = new PostalAddress
                            {
                                DeliverTo = "Demo Buyer",
                                Street = "1234 Demo Street",
                                City = "Shanghai",
                                State = "SH",
                                PostalCode = "200000",
                                Country = new Country
                                {
                                    IsoCountryCode = "CN",
                                    Name = "China",
                                },
                            },
                        },
                    },
                },
            },
        };

        if (userEmail is not null)
        {
            doc.Request.PunchOutSetupRequest.Extrinsics.Add(
                new Extrinsic { Name = "UserEmail", Value = userEmail });
        }

        if (costCenter is not null)
        {
            doc.Request.PunchOutSetupRequest.Extrinsics.Add(
                new Extrinsic { Name = "CostCenter", Value = costCenter });
        }

        return doc;
    }

    /// <summary>
    /// 构建 PunchOutSetupResponse（供应商 → 买家，返回购物页面 URL）
    /// </summary>
    public static CxmlDocument BuildPunchOutSetupResponse(string startPageUrl)
    {
        return new CxmlDocument
        {
            Lang = "en-US",
            PayloadId = Guid.NewGuid().ToString("N"),
            Timestamp = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:sszzz"),
            Response = new CxmlResponse
            {
                Status = new CxmlStatus { Code = "200", Text = "success" },
                PunchOutSetupResponse = new PunchOutSetupResponse
                {
                    StartPage = new StartPage { Url = startPageUrl },
                },
            },
        };
    }

    /// <summary>
    /// 构建错误响应
    /// </summary>
    public static CxmlDocument BuildErrorResponse(string code, string text)
    {
        return new CxmlDocument
        {
            Lang = "en-US",
            PayloadId = Guid.NewGuid().ToString("N"),
            Timestamp = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:sszzz"),
            Response = new CxmlResponse
            {
                Status = new CxmlStatus { Code = code, Text = text },
            },
        };
    }

    /// <summary>
    /// 构建 PunchOutOrderMessage（供应商 → 买家，返回购物车内容）
    /// </summary>
    public static CxmlDocument BuildPunchOutOrderMessage(
        string supplierAnid,
        string buyerAnid,
        string buyerCookie,
        List<CartItem> cartItems)
    {
        var totalAmount = cartItems.Sum(i => i.UnitPrice * i.Quantity);

        var doc = new CxmlDocument
        {
            PayloadId = $"{Guid.NewGuid():N}@punchout-demo",
            Timestamp = DateTimeOffset.UtcNow.ToString("yyyy-MM-ddTHH:mm:sszzz"),
            Header = new CxmlHeader
            {
                From = new CxmlParty
                {
                    Credential = new CxmlCredential
                    {
                        Domain = "NetworkID",
                        Identity = supplierAnid,
                    },
                },
                To = new CxmlParty
                {
                    Credential = new CxmlCredential
                    {
                        Domain = "NetworkID",
                        Identity = buyerAnid,
                    },
                },
                Sender = new CxmlSender
                {
                    Credential = new CxmlCredential
                    {
                        Domain = "punchout-demo",
                        Identity = "PunchOutOrderMessage",
                    },
                    UserAgent = "Thor PunchOut Demo Supplier",
                },
            },
            Message = new CxmlMessage
            {
                PunchOutOrderMessage = new PunchOutOrderMessage
                {
                    BuyerCookie = buyerCookie,
                    Header = new PunchOutOrderMessageHeader
                    {
                        OperationAllowed = "edit",
                        Total = new Money
                        {
                            Value = new MoneyValue
                            {
                                Currency = "USD",
                                Amount = totalAmount.ToString("F2"),
                            },
                        },
                    },
                    Items = cartItems.Select(item => new ItemIn
                    {
                        Quantity = item.Quantity.ToString(),
                        ItemId = new ItemId
                        {
                            SupplierPartId = item.PartId,
                            SupplierPartAuxiliaryId = item.AuxiliaryId,
                        },
                        ItemDetail = new ItemDetail
                        {
                            UnitPrice = new Money
                            {
                                Value = new MoneyValue
                                {
                                    Currency = "USD",
                                    Amount = item.UnitPrice.ToString("F2"),
                                },
                            },
                            Description = new Description
                            {
                                Lang = "en-US",
                                Value = item.Description,
                            },
                            UnitOfMeasure = item.UnitOfMeasure,
                            Classification = new Classification
                            {
                                Domain = "UNSPSC",
                                Code = item.ClassificationCode,
                            },
                        },
                        SupplierId = new SupplierId
                        {
                            Domain = "NetworkID",
                            Identity = supplierAnid,
                        },
                    }).ToList(),
                },
            },
        };

        return doc;
    }
}

/// <summary>
/// 购物车项目（简化模型，用于在内存中构建 POOM）
/// </summary>
public class CartItem
{
    public string PartId { get; set; } = string.Empty;
    public string? AuxiliaryId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; } = 1;
    public string UnitOfMeasure { get; set; } = "EA";
    public string ClassificationCode { get; set; } = "44121704";
}
