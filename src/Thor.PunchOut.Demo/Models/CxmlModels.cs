using System.Xml.Serialization;

namespace Thor.PunchOut.Demo.Models;

/// <summary>
/// cXML 根元素，承载 PunchOut 协议的所有消息类型
/// </summary>
[XmlRoot("cXML")]
public class CxmlDocument
{
    [XmlAttribute("payloadID")]
    public string PayloadId { get; set; } = string.Empty;

    [XmlAttribute("timestamp")]
    public string Timestamp { get; set; } = string.Empty;

    [XmlAttribute("lang", Namespace = "http://www.w3.org/XML/1998/namespace")]
    public string? Lang { get; set; }

    [XmlElement("Header")]
    public CxmlHeader? Header { get; set; }

    [XmlElement("Request")]
    public CxmlRequest? Request { get; set; }

    [XmlElement("Response")]
    public CxmlResponse? Response { get; set; }

    [XmlElement("Message")]
    public CxmlMessage? Message { get; set; }
}

public class CxmlHeader
{
    [XmlElement("From")]
    public CxmlParty From { get; set; } = new();

    [XmlElement("To")]
    public CxmlParty To { get; set; } = new();

    [XmlElement("Sender")]
    public CxmlSender Sender { get; set; } = new();
}

public class CxmlParty
{
    [XmlElement("Credential")]
    public CxmlCredential Credential { get; set; } = new();
}

public class CxmlCredential
{
    [XmlAttribute("domain")]
    public string Domain { get; set; } = string.Empty;

    [XmlElement("Identity")]
    public string Identity { get; set; } = string.Empty;

    [XmlElement("SharedSecret")]
    public string? SharedSecret { get; set; }
}

public class CxmlSender
{
    [XmlElement("Credential")]
    public CxmlCredential Credential { get; set; } = new();

    [XmlElement("UserAgent")]
    public string UserAgent { get; set; } = string.Empty;
}

public class CxmlRequest
{
    [XmlElement("PunchOutSetupRequest")]
    public PunchOutSetupRequest? PunchOutSetupRequest { get; set; }
}

/// <summary>
/// PunchOutSetupRequest - 由买家发送给供应商，用于建立 PunchOut 会话
/// </summary>
public class PunchOutSetupRequest
{
    [XmlAttribute("operation")]
    public string Operation { get; set; } = "create";

    [XmlElement("BuyerCookie")]
    public string BuyerCookie { get; set; } = string.Empty;

    [XmlElement("Extrinsic")]
    public List<Extrinsic> Extrinsics { get; set; } = [];

    [XmlElement("BrowserFormPost")]
    public BrowserFormPost? BrowserFormPost { get; set; }

    [XmlElement("SupplierSetup")]
    public SupplierSetup? SupplierSetup { get; set; }

    [XmlElement("ShipTo")]
    public ShipTo? ShipTo { get; set; }

    [XmlElement("SelectedItem")]
    public SelectedItem? SelectedItem { get; set; }
}

public class Extrinsic
{
    [XmlAttribute("name")]
    public string Name { get; set; } = string.Empty;

    [XmlText]
    public string Value { get; set; } = string.Empty;
}

public class BrowserFormPost
{
    [XmlElement("URL")]
    public string Url { get; set; } = string.Empty;
}

public class SupplierSetup
{
    [XmlElement("URL")]
    public string Url { get; set; } = string.Empty;
}

public class ShipTo
{
    [XmlElement("Address")]
    public Address? Address { get; set; }
}

public class Address
{
    [XmlAttribute("addressID")]
    public string AddressId { get; set; } = string.Empty;

    [XmlElement("Name")]
    public string Name { get; set; } = string.Empty;

    [XmlElement("PostalAddress")]
    public PostalAddress? PostalAddress { get; set; }
}

public class PostalAddress
{
    [XmlElement("DeliverTo")]
    public string DeliverTo { get; set; } = string.Empty;

    [XmlElement("Street")]
    public string Street { get; set; } = string.Empty;

    [XmlElement("City")]
    public string City { get; set; } = string.Empty;

    [XmlElement("State")]
    public string State { get; set; } = string.Empty;

    [XmlElement("PostalCode")]
    public string PostalCode { get; set; } = string.Empty;

    [XmlElement("Country")]
    public Country? Country { get; set; }
}

public class Country
{
    [XmlAttribute("isoCountryCode")]
    public string IsoCountryCode { get; set; } = string.Empty;

    [XmlText]
    public string Name { get; set; } = string.Empty;
}

public class SelectedItem
{
    [XmlElement("ItemID")]
    public ItemId? ItemId { get; set; }
}

public class ItemId
{
    [XmlElement("SupplierPartID")]
    public string SupplierPartId { get; set; } = string.Empty;

    [XmlElement("SupplierPartAuxiliaryID")]
    public string? SupplierPartAuxiliaryId { get; set; }
}

public class CxmlResponse
{
    [XmlElement("Status")]
    public CxmlStatus Status { get; set; } = new();

    [XmlElement("PunchOutSetupResponse")]
    public PunchOutSetupResponse? PunchOutSetupResponse { get; set; }
}

public class CxmlStatus
{
    [XmlAttribute("code")]
    public string Code { get; set; } = string.Empty;

    [XmlAttribute("text")]
    public string Text { get; set; } = string.Empty;
}

/// <summary>
/// PunchOutSetupResponse - 由供应商返回给买家，包含购物页面 URL
/// </summary>
public class PunchOutSetupResponse
{
    [XmlElement("StartPage")]
    public StartPage? StartPage { get; set; }
}

public class StartPage
{
    [XmlElement("URL")]
    public string Url { get; set; } = string.Empty;
}

public class CxmlMessage
{
    [XmlElement("PunchOutOrderMessage")]
    public PunchOutOrderMessage? PunchOutOrderMessage { get; set; }
}

/// <summary>
/// PunchOutOrderMessage - 用户在供应商网站购物完成后，将购物车内容发回买家系统
/// </summary>
public class PunchOutOrderMessage
{
    [XmlElement("BuyerCookie")]
    public string BuyerCookie { get; set; } = string.Empty;

    [XmlElement("PunchOutOrderMessageHeader")]
    public PunchOutOrderMessageHeader? Header { get; set; }

    [XmlElement("ItemIn")]
    public List<ItemIn> Items { get; set; } = [];
}

public class PunchOutOrderMessageHeader
{
    [XmlAttribute("operationAllowed")]
    public string OperationAllowed { get; set; } = "edit";

    [XmlElement("Total")]
    public Money? Total { get; set; }
}

public class Money
{
    [XmlElement("Money")]
    public MoneyValue? Value { get; set; }
}

public class MoneyValue
{
    [XmlAttribute("currency")]
    public string Currency { get; set; } = "USD";

    [XmlText]
    public string Amount { get; set; } = "0";
}

public class ItemIn
{
    [XmlAttribute("quantity")]
    public string Quantity { get; set; } = "1";

    [XmlElement("ItemID")]
    public ItemId? ItemId { get; set; }

    [XmlElement("ItemDetail")]
    public ItemDetail? ItemDetail { get; set; }

    [XmlElement("SupplierID")]
    public SupplierId? SupplierId { get; set; }
}

public class ItemDetail
{
    [XmlElement("UnitPrice")]
    public Money? UnitPrice { get; set; }

    [XmlElement("Description")]
    public Description? Description { get; set; }

    [XmlElement("UnitOfMeasure")]
    public string UnitOfMeasure { get; set; } = "EA";

    [XmlElement("Classification")]
    public Classification? Classification { get; set; }
}

public class Description
{
    [XmlAttribute("lang", Namespace = "http://www.w3.org/XML/1998/namespace")]
    public string Lang { get; set; } = "en-US";

    [XmlText]
    public string Value { get; set; } = string.Empty;
}

public class Classification
{
    [XmlAttribute("domain")]
    public string Domain { get; set; } = "UNSPSC";

    [XmlText]
    public string Code { get; set; } = string.Empty;
}

public class SupplierId
{
    [XmlAttribute("domain")]
    public string Domain { get; set; } = "NetworkID";

    [XmlText]
    public string Identity { get; set; } = string.Empty;
}
