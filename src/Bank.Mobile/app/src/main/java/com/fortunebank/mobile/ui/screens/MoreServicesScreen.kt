package com.fortunebank.mobile.ui.screens

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.filled.AccountBalance
import androidx.compose.material.icons.filled.CreditCard
import androidx.compose.material.icons.filled.Savings
import androidx.compose.material.icons.filled.VolunteerActivism
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fortunebank.mobile.ui.theme.*
import com.fortunebank.mobile.viewmodel.RetailUiState
import java.util.Locale
import kotlin.math.pow

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun MoreServicesScreen(
    state: RetailUiState,
    onBack: () -> Unit,
    onDonate: (causeName: String, amount: String, pin: String) -> Unit
) {
    // 1. Virtual Card Controls
    var cardFrozen by remember { mutableStateOf(false) }
    var onlineEnabled by remember { mutableStateOf(true) }
    var intlEnabled by remember { mutableStateOf(true) }

    // 2. Fixed Deposit Calculator
    var depositAmount by remember { mutableStateOf("1000") }
    var depositMonths by remember { mutableStateOf(12) }
    val annualRate = when (depositMonths) {
        3 -> 0.080
        6 -> 0.090
        12 -> 0.105
        else -> 0.115
    }
    val depPrincipal = depositAmount.toDoubleOrNull() ?: 0.0
    val depInterest = depPrincipal * annualRate * (depositMonths / 12.0)

    // 3. Loan EMI Calculator
    var loanAmount by remember { mutableStateOf("5000") }
    var loanMonths by remember { mutableStateOf(24) }
    val monthlyRate = 0.12 / 12.0
    val loanP = loanAmount.toDoubleOrNull() ?: 0.0
    val emi = if (loanP > 0 && loanMonths > 0) {
        val factor = (1 + monthlyRate).pow(loanMonths.toDouble())
        loanP * monthlyRate * factor / (factor - 1)
    } else 0.0

    // 4. Charity Donations
    val causes = listOf("Myanmar Red Cross", "Youth Education Fund", "Flood & Relief Aid")
    var selectedCause by remember { mutableStateOf(causes.first()) }
    var donationAmount by remember { mutableStateOf("5.00") }
    var pin by remember { mutableStateOf("") }
    var showPinDialog by remember { mutableStateOf(false) }

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Fortune Super-App Services", fontWeight = FontWeight.Bold) },
                navigationIcon = {
                    IconButton(onClick = onBack) { Icon(Icons.AutoMirrored.Filled.ArrowBack, "Back") }
                }
            )
        }
    ) { padding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(padding)
                .verticalScroll(rememberScrollState())
                .padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp)
        ) {
            // 1. Virtual Debit Card Controls
            Card(shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
                Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        Icon(Icons.Default.CreditCard, null, tint = FortuneGold)
                        Text("Fortune Virtual Card Controls", fontWeight = FontWeight.Bold, fontSize = 15.sp)
                    }

                    Box(
                        modifier = Modifier
                            .fillMaxWidth()
                            .background(
                                Brush.linearGradient(
                                    if (cardFrozen) listOf(Color(0xFF334155), Color(0xFF1E293B))
                                    else listOf(FortuneNavy, Color(0xFF1D4ED8))
                                ),
                                RoundedCornerShape(16.dp)
                            )
                            .padding(16.dp)
                    ) {
                        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                            Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                                Text("FORTUNE VISA PLATINUM", color = Color(0xFFFBBF24), fontWeight = FontWeight.Bold, fontSize = 11.sp)
                                Text(if (cardFrozen) "LOCKED" else "ACTIVE", color = if (cardFrozen) FortuneRed else FortuneEmerald, fontWeight = FontWeight.Bold, fontSize = 11.sp)
                            }
                            Text("4532  ••••  ••••  ${state.dashboard?.accountNumber?.takeLast(4) ?: "8841"}", color = Color.White, fontWeight = FontWeight.Bold, fontSize = 18.sp)
                            Text(state.dashboard?.fullName?.uppercase() ?: "FORTUNE MEMBER", color = Color(0xFFCBD5E1), fontSize = 12.sp)
                        }
                    }

                    ControlToggleRow("Temporary Card Lock", cardFrozen) { cardFrozen = it }
                    ControlToggleRow("Online & E-Commerce Payments", onlineEnabled) { onlineEnabled = it }
                    ControlToggleRow("International / FX Spend", intlEnabled) { intlEnabled = it }
                }
            }

            // 2. Fixed Deposit Savings Calculator
            Card(shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
                Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        Icon(Icons.Default.Savings, null, tint = FortuneEmerald)
                        Text("Fixed Deposit Calculator", fontWeight = FontWeight.Bold, fontSize = 15.sp)
                    }

                    OutlinedTextField(
                        value = depositAmount,
                        onValueChange = { depositAmount = it },
                        label = { Text("Deposit Principal (USD)") },
                        prefix = { Text("$ ") },
                        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal),
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )

                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
                        listOf(3, 6, 12, 24).forEach { m ->
                            FilterChip(
                                selected = depositMonths == m,
                                onClick = { depositMonths = m },
                                label = { Text("${m}M") },
                                modifier = Modifier.weight(1f)
                            )
                        }
                    }

                    Surface(color = MaterialTheme.colorScheme.surfaceVariant, shape = RoundedCornerShape(12.dp), modifier = Modifier.fillMaxWidth()) {
                        Row(modifier = Modifier.padding(12.dp), horizontalArrangement = Arrangement.SpaceBetween) {
                            Column {
                                Text("Interest (${String.format(Locale.US, "%.1f", annualRate * 100)}% p.a.)", fontSize = 11.sp, color = Color.Gray)
                                Text("+$${String.format(Locale.US, "%,.2f", depInterest)}", fontWeight = FontWeight.Bold, color = FortuneEmerald, fontSize = 16.sp)
                            }
                            Column(horizontalAlignment = Alignment.End) {
                                Text("Maturity Payout", fontSize = 11.sp, color = Color.Gray)
                                Text("$${String.format(Locale.US, "%,.2f", depPrincipal + depInterest)}", fontWeight = FontWeight.Bold, fontSize = 16.sp)
                            }
                        }
                    }
                }
            }

            // 3. Loan EMI Estimator
            Card(shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
                Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        Icon(Icons.Default.AccountBalance, null, tint = Color(0xFF38BDF8))
                        Text("Personal Loan EMI Estimator (12% APR)", fontWeight = FontWeight.Bold, fontSize = 15.sp)
                    }

                    OutlinedTextField(
                        value = loanAmount,
                        onValueChange = { loanAmount = it },
                        label = { Text("Loan Amount (USD)") },
                        prefix = { Text("$ ") },
                        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal),
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )

                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
                        listOf(12, 24, 36, 48).forEach { m ->
                            FilterChip(
                                selected = loanMonths == m,
                                onClick = { loanMonths = m },
                                label = { Text("${m}M") },
                                modifier = Modifier.weight(1f)
                            )
                        }
                    }

                    Text(
                        text = "Estimated Monthly Installment: $${String.format(Locale.US, "%,.2f", emi)} / mo",
                        fontWeight = FontWeight.Bold,
                        color = FortuneGold,
                        fontSize = 15.sp
                    )
                }
            }

            // 4. Charity & Community Donations (Real Ledger Payment)
            Card(shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
                Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        Icon(Icons.Default.VolunteerActivism, null, tint = Color(0xFFF43F5E))
                        Text("Charity & Donations", fontWeight = FontWeight.Bold, fontSize = 15.sp)
                    }

                    causes.forEach { cause ->
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            RadioButton(selected = selectedCause == cause, onClick = { selectedCause = cause })
                            Text(cause, fontSize = 14.sp)
                        }
                    }

                    OutlinedTextField(
                        value = donationAmount,
                        onValueChange = { donationAmount = it },
                        label = { Text("Donation Amount (USD)") },
                        prefix = { Text("$ ") },
                        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal),
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )

                    Button(
                        onClick = { pin = ""; showPinDialog = true },
                        enabled = !state.isLoading && state.dashboard?.accountStatus == "ACTIVE" && donationAmount.isNotBlank(),
                        colors = ButtonDefaults.buttonColors(containerColor = FortuneEmerald),
                        shape = RoundedCornerShape(12.dp),
                        modifier = Modifier.fillMaxWidth().height(48.dp)
                    ) {
                        Text("Donate $$donationAmount Now", color = Color.White, fontWeight = FontWeight.Bold)
                    }
                }
            }

            Spacer(Modifier.height(16.dp))
        }
    }

    if (showPinDialog) {
        AlertDialog(
            onDismissRequest = { if (!state.isLoading) showPinDialog = false },
            title = { Text("Authorize Donation", fontWeight = FontWeight.Bold) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Text("Donating $$donationAmount to $selectedCause.", fontSize = 13.sp)
                    OutlinedTextField(
                        value = pin,
                        onValueChange = { if (it.length <= 6 && it.all(Char::isDigit)) pin = it },
                        label = { Text("Enter 6-Digit PIN") },
                        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword),
                        visualTransformation = PasswordVisualTransformation(),
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                }
            },
            confirmButton = {
                Button(
                    onClick = {
                        showPinDialog = false
                        onDonate(selectedCause, donationAmount, pin)
                    },
                    enabled = pin.length == 6 && !state.isLoading,
                    colors = ButtonDefaults.buttonColors(containerColor = FortuneEmerald)
                ) { Text("Confirm Donation", color = Color.White) }
            },
            dismissButton = { TextButton(onClick = { showPinDialog = false }) { Text("Cancel") } }
        )
    }
}

@Composable
private fun ControlToggleRow(label: String, checked: Boolean, onCheckedChange: (Boolean) -> Unit) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.SpaceBetween,
        verticalAlignment = Alignment.CenterVertically
    ) {
        Text(label, fontSize = 13.sp)
        Switch(checked = checked, onCheckedChange = onCheckedChange)
    }
}