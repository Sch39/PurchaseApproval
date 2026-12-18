namespace PurchaseApproval.Plugins.Common;

internal static class  Schema
{
    internal const string Request = "sch39_purchaserequest";
    internal const string Item = "sch39_purchaseitem";
    internal const string Approval = "sch39_purchaseapproval";
    internal const string Audit = "sch39_purchaseauditlog";
    internal const string Config = "sch39_purchaseconfiguration";
    internal const string Parent = "sch39_purchaserequest";
    internal const string Status = "sch39_requeststatus";
    internal const string Decision = "sch39_decision";
    internal const int Draft = 100_000_000, Submitted = 100_000_001,
        PendingManager = 100_000_002, PendingFinance = 100_000_003,
        Approved = 100_000_004, Rejected = 100_000_005;
    internal const int Manager = 100_000_000, Finance = 100_000_001;
    internal const int DecisionPending = 100_000_000,
        DecisionApproved = 100_000_001, DecisionRejected = 100_000_002;
    internal const string InternalStatusMarker = "sch39_internal_status_transition";

    internal const string TransactionCurrencyId = "transactioncurrencyid";
    internal const string IsoCurrencyCode = "isocurrencycode";
    internal const string ParentSystemUserId = "parentsystemuserid";
    internal const string IsDisabled = "isdisabled";

    internal const string SystemUser = "systemuser";
    internal const string TransactionCurrency = "transactioncurrency";

    internal const string PreImage = "PreImage";
    internal const string PostImage = "PostImage";
}