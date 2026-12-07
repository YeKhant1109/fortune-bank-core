package com.fortunebank.mobile.ui.screens


import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.filled.CardGiftcard
import androidx.compose.material.icons.filled.Email
import androidx.compose.material.icons.filled.SportsEsports
import androidx.compose.material.icons.filled.Storefront
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fortunebank.mobile.ui.theme.*
import com.fortunebank.mobile.viewmodel.RetailUiState
import java.util.UUID

private data class GiftCardBrand(
    val billerCode: String,
    val name: String,
    val tagline: String,
    val accent: Color,
    val icon: ImageVector,
    val recipientLabel: String,
    val recipientPlaceholder: String
)

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun GiftCardsScreen(
    state: RetailUiState,
    onBack: () -> Unit,
    onBuyGiftCard: (billerCode: String, target: String, amount: String, pin: String) -> Unit
) {
    val brands = remember {
        listOf(
            GiftCardBrand("STEAM_GC", "Steam Wallet", "PC Games & Market", Color(0xFF38BDF8), Icons.Default.SportsEsports, "Delivery Email", "e.g. player@email.com"),
            GiftCardBrand("MLBB_DIA", "Mobile Legends", "Instant Diamonds", Color(0xFFF59E0B), Icons.Default.SportsEsports, "User ID (Zone ID)", "e.g. 18492011 (2044)"),
            GiftCardBrand("APPLE_GC", "Apple Gift Card", "App Store & iCloud", Color(0xFF94A3B8), Icons.Default.CardGiftcard, "Delivery Email", "e.g. name@icloud.com"),
            GiftCardBrand("GPLAY_GC", "Google Play", "Apps & Subscriptions", Color(0xFF10B981), Icons.Default.Storefront, "Delivery Email", "e.g. user@gmail.com"),
            GiftCardBrand("PSN_GC", "PlayStation", "PSN Store Voucher", Color(0xFF3B82F6), Icons.Default.SportsEsports, "Delivery Email", "e.g. gamer@email.com"),
            GiftCardBrand("ROBLOX_GC", "Roblox Robux", "Digital Robux PIN", Color(0xFFEF4444), Icons.Default.CardGiftcard, "Roblox Username / Email", "e.g. AceBuilder99")
        )
    }

    val denominations = listOf("5.00", "10.00", "20.00", "50.00", "100.00")

    var selected by remember { mutableStateOf(brands.first()) }
    var selectedAmount by remember { mutableStateOf("10.00") }
    var recipient by remember { mutableStateOf("") }
    var pin by remember { mutableStateOf("") }
    var showPinDialog by remember { mutableStateOf(false) }

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Gift Cards & Vouchers", fontWeight = FontWeight.Bold) },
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
            Text("Select Brand", fontWeight = FontWeight.Bold, fontSize = 15.sp)

            Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                brands.chunked(2).forEach { rowBrands ->
                    Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
                        rowBrands.forEach { brand ->
                            val isChosen = selected.billerCode == brand.billerCode
                            OutlinedCard(
                                modifier = Modifier
                                    .weight(1f)
                                    .clickable {
                                        if (selected.billerCode != brand.billerCode) {
                                            selected = brand
                                            recipient = ""
                                        }
                                    },
                                shape = RoundedCornerShape(14.dp),
                                border = BorderStroke(
                                    width = if (isChosen) 2.dp else 1.dp,
                                    color = if (isChosen) FortuneGold else MaterialTheme.colorScheme.outlineVariant
                                ),
                                colors = CardDefaults.cardColors(
                                    containerColor = if (isChosen) FortuneGold.copy(alpha = 0.10f) else MaterialTheme.colorScheme.surface
                                )
                            ) {
                                Row(
                                    modifier = Modifier.padding(12.dp),
                                    verticalAlignment = Alignment.CenterVertically,
                                    horizontalArrangement = Arrangement.spacedBy(10.dp)
                                ) {
                                    Box(
                                        modifier = Modifier
                                            .size(38.dp)
                                            .clip(CircleShape)
                                            .background(brand.accent.copy(alpha = 0.18f)),
                                        contentAlignment = Alignment.Center
                                    ) {
                                        Icon(brand.icon, null, tint = brand.accent, modifier = Modifier.size(20.dp))
                                    }
                                    Column {
                                        Text(brand.name, fontWeight = FontWeight.Bold, fontSize = 13.sp, maxLines = 1)
                                        Text(brand.tagline, fontSize = 11.sp, color = Color.Gray, maxLines = 1)
                                    }
                                }
                            }
                        }
                    }
                }
            }

            Card(shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
                Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    Text("Voucher Value (USD)", fontWeight = FontWeight.Bold, fontSize = 14.sp)

                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
                        denominations.take(3).forEach { amt ->
                            FilterChip(
                                selected = selectedAmount == amt,
                                onClick = { selectedAmount = amt },
                                label = { Text("$$amt") },
                                modifier = Modifier.weight(1f)
                            )
                        }
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
                        denominations.drop(3).forEach { amt ->
                            FilterChip(
                                selected = selectedAmount == amt,
                                onClick = { selectedAmount = amt },
                                label = { Text("$$amt") },
                                modifier = Modifier.weight(1f)
                            )
                        }
                    }

                    OutlinedTextField(
                        value = recipient,
                        onValueChange = { recipient = it },
                        label = { Text(selected.recipientLabel) },
                        placeholder = { Text(selected.recipientPlaceholder) },
                        leadingIcon = { Icon(Icons.Default.Email, null, tint = selected.accent) },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )

                    Text(
                        "A verified digital redeem code will be issued on your official Fortune Bank receipt immediately after PIN confirmation.",
                        fontSize = 12.sp,
                        color = Color.Gray
                    )
                }
            }

            state.errorMessage?.let {
                Text(it, color = MaterialTheme.colorScheme.error, fontSize = 13.sp)
            }

            Button(
                onClick = { pin = ""; showPinDialog = true },
                enabled = !state.isLoading && recipient.isNotBlank(),
                modifier = Modifier.fillMaxWidth().height(54.dp),
                shape = RoundedCornerShape(14.dp),
                colors = ButtonDefaults.buttonColors(containerColor = FortuneGold)
            ) {
                Text("Buy ${selected.name} • $$selectedAmount", color = Color.White, fontWeight = FontWeight.Bold, fontSize = 15.sp)
            }
        }
    }

    if (showPinDialog) {
        AlertDialog(
            onDismissRequest = { if (!state.isLoading) showPinDialog = false },
            title = { Text("Confirm Gift Card Purchase", fontWeight = FontWeight.Bold) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Text("Buying ${selected.name} ($$selectedAmount) for ${recipient.trim()}.", fontSize = 13.sp)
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
                        val rawCode = UUID.randomUUID().toString().replace("-", "").uppercase()
                        val voucher = "VCH-${rawCode.substring(0, 4)}-${rawCode.substring(4, 8)}"
                        onBuyGiftCard(selected.billerCode, "${recipient.trim()} | $voucher", selectedAmount, pin)
                    },
                    enabled = pin.length == 6 && !state.isLoading,
                    colors = ButtonDefaults.buttonColors(containerColor = FortuneEmerald)
                ) { Text("Pay & Issue Code", color = Color.White) }
            },
            dismissButton = { TextButton(onClick = { showPinDialog = false }) { Text("Cancel") } }
        )
    }
}