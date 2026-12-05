param(
    [Parameter(Mandatory = $true)]
    [string]$BaseUrl   # Example: http://localhost:5142 (no trailing slash)
)

$BaseUrl = $BaseUrl.TrimEnd('/')
$passed = 0
$failed = 0

function Invoke-BankApi {
    param(
        [string]$Method,
        [string]$Path,
        [string]$Token = "",
        [hashtable]$ExtraHeaders = @{},
        [object]$Body = $null
    )

    $headers = @{}
    if ($Token) { $headers["Authorization"] = "Bearer $Token" }
    foreach ($k in $ExtraHeaders.Keys) { $headers[$k] = $ExtraHeaders[$k] }

    $params = @{
        Method      = $Method
        Uri         = "$BaseUrl$Path"
        Headers     = $headers
        ContentType = "application/json"
    }
    if ($null -ne $Body) {
        $params["Body"] = ($Body | ConvertTo-Json -Depth 5)
    }

    try {
        $res = Invoke-WebRequest @params -UseBasicParsing
        $parsed = if ($res.Content) { $res.Content | ConvertFrom-Json } else { $null }
        return [PSCustomObject]@{ Status = [int]$res.StatusCode; Data = $parsed; Raw = $res.Content }
    }
    catch {
        $status = 0
        if ($_.Exception.Response) { $status = [int]$_.Exception.Response.StatusCode }
        $raw = if ($_.ErrorDetails -and $_.ErrorDetails.Message) { $_.ErrorDetails.Message } else { $_.Exception.Message }
        return [PSCustomObject]@{ Status = $status; Data = $null; Raw = $raw }
    }
}

function Assert-Check {
    param([int]$Num, [string]$Label, [bool]$Condition, [string]$Detail)
    if ($Condition) {
        Write-Host ("[PASS] #{0:D2} {1} -> {2}" -f $Num, $Label, $Detail) -ForegroundColor Green
        $script:passed++
    } else {
        Write-Host ("[FAIL] #{0:D2} {1} -> {2}" -f $Num, $Label, $Detail) -ForegroundColor Red
        $script:failed++
    }
}

Write-Host "`n=== Fortune Bank Part 3 End-to-End Verification ===" -ForegroundColor Cyan

# 1. Teller Login
$r1 = Invoke-BankApi -Method POST -Path "/api/v1/branch/auth/login" -Body @{ username = "teller01"; password = "Password123!" }
$TELLER_JWT = $r1.Data.accessToken
Assert-Check 1 "Teller Login" ($r1.Status -eq 200 -and $r1.Data.role -eq "BRANCH_TELLER" -and $r1.Data.channel -eq "BRANCH") "HTTP $($r1.Status), Role=$($r1.Data.role)"

# 2. Teller Cash Deposit ($500.00 -> Alice 1000-0001)
$r2 = Invoke-BankApi -Method POST -Path "/api/v1/branch/cash/deposit" -Token $TELLER_JWT -Body @{ accountNumber = "1000-0001"; amount = 500.00; description = "Initial counter deposit" }
Assert-Check 2 "Teller Cash Deposit" ($r2.Status -eq 200 -and $r2.Data.referenceCode.StartsWith("FTB-DEP-") -and [decimal]$r2.Data.customerNewBalance -eq 500.00 -and [decimal]$r2.Data.vaultBalance -eq 500.00) "HTTP $($r2.Status), Ref=$($r2.Data.referenceCode), Alice=$($r2.Data.customerNewBalance), Vault=$($r2.Data.vaultBalance)"

# 3. Retail Login (Alice)
$r3 = Invoke-BankApi -Method POST -Path "/api/v1/retail/auth/login" -Body @{ emailOrPhone = "alice@example.com"; password = "Password123!" }
$ALICE_JWT = $r3.Data.accessToken
Assert-Check 3 "Alice Retail Login" ($r3.Status -eq 200 -and $r3.Data.channel -eq "RETAIL") "HTTP $($r3.Status), Channel=$($r3.Data.channel)"

# 4. Retail Dashboard (Alice)
$r4 = Invoke-BankApi -Method GET -Path "/api/v1/retail/dashboard" -Token $ALICE_JWT
Assert-Check 4 "Alice Dashboard" ($r4.Status -eq 200 -and $r4.Data.accountNumber -eq "1000-0001" -and $r4.Data.accountStatus -eq "ACTIVE" -and [decimal]$r4.Data.balance -eq 500.00 -and @($r4.Data.recentTransactions).Count -eq 1) "HTTP $($r4.Status), Balance=$($r4.Data.balance), RecentTx=$(@($r4.Data.recentTransactions).Count)"

# 5. Negative RBAC Test (Alice tries Teller Deposit)
$r5 = Invoke-BankApi -Method POST -Path "/api/v1/branch/cash/deposit" -Token $ALICE_JWT -Body @{ accountNumber = "1000-0001"; amount = 9999.00; description = "Privilege attack" }
Assert-Check 5 "Negative RBAC Isolation" ($r5.Status -eq 403) "HTTP $($r5.Status) (Expected 403 Forbidden)"

# 6. Retail P2P Transfer ($125.50 Alice -> Bob)
$idemKey = "11111111-aaaa-bbbb-cccc-000000000001"
$p2pBody = @{ toAccountNumber = "1000-0002"; amount = 125.50; pin = "123456"; description = "Lunch split" }
$r6 = Invoke-BankApi -Method POST -Path "/api/v1/retail/transfers" -Token $ALICE_JWT -ExtraHeaders @{ "Idempotency-Key" = $idemKey } -Body $p2pBody
Assert-Check 6 "Alice P2P Transfer" ($r6.Status -eq 200 -and $r6.Data.referenceCode.StartsWith("FTB-P2P-") -and [decimal]$r6.Data.senderNewBalance -eq 374.50) "HTTP $($r6.Status), Ref=$($r6.Data.referenceCode), NewBal=$($r6.Data.senderNewBalance)"

# 7. Idempotency Replay (Exact Same Key & Payload)
$r7 = Invoke-BankApi -Method POST -Path "/api/v1/retail/transfers" -Token $ALICE_JWT -ExtraHeaders @{ "Idempotency-Key" = $idemKey } -Body $p2pBody
Assert-Check 7 "Idempotency Replay" ($r7.Status -eq 200 -and $r7.Data.journalId -eq $r6.Data.journalId -and $r7.Data.referenceCode -eq $r6.Data.referenceCode) "HTTP $($r7.Status), SameJournal=$($r7.Data.journalId -eq $r6.Data.journalId)"

# 8. Overdraft Guard ($999.00 with New Key)
$r8 = Invoke-BankApi -Method POST -Path "/api/v1/retail/transfers" -Token $ALICE_JWT -ExtraHeaders @{ "Idempotency-Key" = ([guid]::NewGuid().ToString()) } -Body @{ toAccountNumber = "1000-0002"; amount = 999.00; pin = "123456"; description = "Overdraft test" }
Assert-Check 8 "Overdraft Guard" ($r8.Status -eq 422) "HTTP $($r8.Status), Body=$($r8.Raw)"

# 9. Compliance Login -> Pending KYC -> Approve Charlie
$r9a = Invoke-BankApi -Method POST -Path "/api/v1/branch/auth/login" -Body @{ username = "compliance01"; password = "Password123!" }
$COMPLIANCE_JWT = $r9a.Data.accessToken
$r9b = Invoke-BankApi -Method GET -Path "/api/v1/compliance/kyc/pending" -Token $COMPLIANCE_JWT
$kycId = @($r9b.Data)[0].kycId
$r9c = Invoke-BankApi -Method POST -Path "/api/v1/compliance/kyc/$kycId/decision" -Token $COMPLIANCE_JWT -Body @{ approve = $true; reviewNote = "NRC verified at branch" }
Assert-Check 9 "Compliance KYC Approval" ($r9c.Status -eq 200 -and $r9c.Data.accountStatus -eq "ACTIVE") "HTTP $($r9c.Status), CharlieStatus=$($r9c.Data.accountStatus)"

# 10. Account Freeze -> Blocked Transfer -> Unfreeze
$r10a = Invoke-BankApi -Method POST -Path "/api/v1/compliance/accounts/1000-0001/status" -Token $COMPLIANCE_JWT -Body @{ freeze = $true; complianceReason = "Suspicious velocity review" }
$r10b = Invoke-BankApi -Method POST -Path "/api/v1/retail/transfers" -Token $ALICE_JWT -ExtraHeaders @{ "Idempotency-Key" = ([guid]::NewGuid().ToString()) } -Body @{ toAccountNumber = "1000-0002"; amount = 10.00; pin = "123456"; description = "Blocked while frozen" }
$r10c = Invoke-BankApi -Method POST -Path "/api/v1/compliance/accounts/1000-0001/status" -Token $COMPLIANCE_JWT -Body @{ freeze = $false; complianceReason = "Review cleared" }
Assert-Check 10 "Freeze / Block / Unfreeze" ($r10a.Status -eq 200 -and $r10b.Status -eq 422 -and $r10c.Status -eq 200) "Freeze=$($r10a.Status), BlockedTx=$($r10b.Status), Unfreeze=$($r10c.Status)"

# 11. System Admin Reconciliation Check
$r11a = Invoke-BankApi -Method POST -Path "/api/v1/branch/auth/login" -Body @{ username = "admin01"; password = "Password123!" }
$ADMIN_JWT = $r11a.Data.accessToken
$r11b = Invoke-BankApi -Method GET -Path "/api/v1/admin/reconciliation" -Token $ADMIN_JWT
Assert-Check 11 "Admin Global Reconciliation" ($r11b.Status -eq 200 -and [decimal]$r11b.Data.totalDebits -eq 625.50 -and [decimal]$r11b.Data.totalCredits -eq 625.50 -and [decimal]$r11b.Data.netDifference -eq 0 -and $r11b.Data.isBalanced -eq $true) "Debits=$($r11b.Data.totalDebits), Credits=$($r11b.Data.totalCredits), Balanced=$($r11b.Data.isBalanced)"

# 12. Logout & Redis JWT Revocation Proof
$r12a = Invoke-BankApi -Method POST -Path "/api/v1/retail/auth/logout" -Token $ALICE_JWT
$r12b = Invoke-BankApi -Method GET -Path "/api/v1/retail/dashboard" -Token $ALICE_JWT
Assert-Check 12 "Logout & Redis Token Revocation" ($r12a.Status -eq 200 -and $r12b.Status -eq 401) "Logout=$($r12a.Status), PostLogoutDashboard=$($r12b.Status)"

Write-Host "`nSummary: $passed / 12 PASSED, $failed FAILED" -ForegroundColor $(if ($failed -eq 0) { "Green" } else { "Red" })