using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Bank.Desktop.Services;

public sealed class LocalizationService : ObservableObject
{
    public static LocalizationService Instance { get; } = new();

    private string _languageCode = "EN";
    public string LanguageCode => _languageCode;
    public string LanguageToggleLabel => _languageCode == "EN" ? "MY (မြန်မာ)" : "EN (English)";

    private static readonly Dictionary<string, (string En, string My)> Dict = new()
    {
        ["Workspace"] = ("WORKSPACE", "လုပ်ငန်းခွင်"),
        ["Administration"] = ("ADMINISTRATION", "စီမံခန့်ခွဲမှု"),
        ["NavOverview"] = ("Branch Overview", "ဘဏ်ခွဲ အကျဉ်းချုပ်"),
        ["NavTeller"] = ("Teller Cash Counter", "ငွေသွင်း / ငွေထုတ် ကောင်တာ"),
        ["NavKyc"] = ("KYC Verification Queue", "KYC စစ်ဆေးရန်စာရင်း"),
        ["NavFreeze"] = ("Account Freeze Control", "အကောင့် ယာယီပိတ်သိမ်းမှု"),
        ["NavAudit"] = ("Audit & Reconciliation", "စာရင်းစစ် နှင့် တိုက်ဆိုင်စစ်ဆေးမှု"),
        ["NavStaff"] = ("Staff Management", "ဝန်ထမ်း စီမံခန့်ခွဲမှု"),
        ["NavAi"] = ("Smart AI Copilot", "Smart AI လက်ထောက်"),
        ["SignOut"] = ("Sign Out (Revoke Session)", "ထွက်မည် (Session ပိတ်မည်)"),
        ["LedgerOnline"] = ("Core Ledger Online", "Core Ledger ချိတ်ဆက်ပြီး"),
        ["StaffHeading"] = ("Staff Access & Role Provisioning", "ဝန်ထမ်း အကောင့် နှင့် လုပ်ပိုင်ခွင့် စီမံမှု"),
        ["StaffSub"] = ("Provision new branch personnel or revoke workstation access immediately.", "ဘဏ်ဝန်ထမ်းအသစ် ထည့်သွင်းခြင်း သို့မဟုတ် ဝင်ရောက်ခွင့် ပိတ်သိမ်းခြင်း။"),
        ["RefreshDir"] = ("Refresh Directory", "စာရင်း ပြန်ယူမည်"),
        ["ActiveInactiveTitle"] = ("Active & Inactive Branch Employees", "ဘဏ်ခွဲ ဝန်ထမ်းစာရင်း"),
        ["ToggleStatusBtn"] = ("Toggle Selected Active / Inactive", "ရွေးချယ်ထားသူ အခြေအနေ ပြောင်းမည်"),
        ["ColUsername"] = ("USERNAME", "အသုံးပြုသူအမည်"),
        ["ColFullName"] = ("FULL NAME", "အမည်အပြည့်အစုံ"),
        ["ColRole"] = ("ROLE", "ရာထူး / လုပ်ပိုင်ခွင့်"),
        ["ColStatus"] = ("STATUS", "အခြေအနေ"),
        ["ActiveBadge"] = ("Active", "ဖွင့်ထား"),
        ["InactiveBadge"] = ("Inactive", "ပိတ်ထား"),
        ["ProvisionTitle"] = ("Provision New Employee", "ဝန်ထမ်းအသစ် ဖွင့်မည်"),
        ["ProvisionSub"] = ("Passwords are hashed with Argon2id and logged to security_audit_logs.", "စကားဝှက်ကို Argon2id ဖြင့် ကာကွယ်ပြီး Audit Log တွင် မှတ်တမ်းတင်သည်။"),
        ["CreateEmpBtn"] = ("Create Employee Account", "ဝန်ထမ်းအကောင့် ဖန်တီးမည်"),
        ["AiTitle"] = ("Fortune Bank Smart AI Copilot", "Fortune Bank Smart AI လက်ထောက်"),
        ["AiSub"] = ("Live branch telemetry analysis, audit risk scanning, and compliance drafting.", "ဘဏ်ခွဲ အချက်အလက် စိစစ်ခြင်း၊ စာရင်းစစ် အန္တရာယ် ရှာဖွေခြင်း နှင့် အကြံပြုချက်များ။"),
        ["AiSendBtn"] = ("Ask AI", "မေးမည်")
    };

    private string T(string key) =>
        Dict.TryGetValue(key, out var pair)
            ? (_languageCode == "MY" ? pair.My : pair.En)
            : key;

    public void SetLanguage(string code)
    {
        var normalized = code == "MY" ? "MY" : "EN";
        if (_languageCode == normalized) return;
        _languageCode = normalized;
        OnPropertyChanged(string.Empty); // Refreshes every bound label across all views
    }

    public void ToggleLanguage() => SetLanguage(_languageCode == "EN" ? "MY" : "EN");

    public string Workspace => T(nameof(Workspace));
    public string Administration => T(nameof(Administration));
    public string NavOverview => T(nameof(NavOverview));
    public string NavTeller => T(nameof(NavTeller));
    public string NavKyc => T(nameof(NavKyc));
    public string NavFreeze => T(nameof(NavFreeze));
    public string NavAudit => T(nameof(NavAudit));
    public string NavStaff => T(nameof(NavStaff));
    public string NavAi => T(nameof(NavAi));
    public string SignOut => T(nameof(SignOut));
    public string LedgerOnline => T(nameof(LedgerOnline));
    public string StaffHeading => T(nameof(StaffHeading));
    public string StaffSub => T(nameof(StaffSub));
    public string RefreshDir => T(nameof(RefreshDir));
    public string ActiveInactiveTitle => T(nameof(ActiveInactiveTitle));
    public string ToggleStatusBtn => T(nameof(ToggleStatusBtn));
    public string ColUsername => T(nameof(ColUsername));
    public string ColFullName => T(nameof(ColFullName));
    public string ColRole => T(nameof(ColRole));
    public string ColStatus => T(nameof(ColStatus));
    public string ActiveBadge => T(nameof(ActiveBadge));
    public string InactiveBadge => T(nameof(InactiveBadge));
    public string ProvisionTitle => T(nameof(ProvisionTitle));
    public string ProvisionSub => T(nameof(ProvisionSub));
    public string CreateEmpBtn => T(nameof(CreateEmpBtn));
    public string AiTitle => T(nameof(AiTitle));
    public string AiSub => T(nameof(AiSub));
    public string AiSendBtn => T(nameof(AiSendBtn));
}