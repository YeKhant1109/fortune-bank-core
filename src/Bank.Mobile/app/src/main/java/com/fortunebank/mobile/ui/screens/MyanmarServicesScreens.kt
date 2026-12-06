package com.fortunebank.mobile.ui.screens

import android.graphics.Bitmap
import android.graphics.Color as AndroidColor
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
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
import androidx.compose.material.icons.filled.Bolt
import androidx.compose.material.icons.filled.CheckCircle
import androidx.compose.material.icons.filled.ContentCopy
import androidx.compose.material.icons.filled.PhoneAndroid
import androidx.compose.material.icons.filled.Wifi
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalClipboardManager
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fortunebank.mobile.ui.theme.*
import com.fortunebank.mobile.viewmodel.RetailUiState
import com.google.zxing.BarcodeFormat
import com.google.zxing.qrcode.QRCodeWriter

private data class MyanmarBiller(
    val code: String,
    val category: String,
    val title: String,
    val subtitle: String,
    val accent: Color,
    val icon: ImageVector,
    val fieldLabel: String,
    val placeholder: String,
    val keyboardType: KeyboardType
)

// BM-08: Myanmar Mobile Top-Up & Utility Bill Payment
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun MyanmarBillPayScreen(
    state: RetailUiState,
    onBack: () -> Unit,
    onPay: (category: String, billerCode: String, target: String, amount: String, pin: String) -> Unit
) {
    val telecomBillers = remember {
        listOf(
            MyanmarBiller("MPT", "MOBILE_TOPUP", "MPT", "4G / 5G Prepaid", Color(0xFFF59E0B), Icons.Default.PhoneAndroid, "Mobile Number", "e.g. 09421001234", KeyboardType.Phone),
            MyanmarBiller("ATOM", "MOBILE_TOPUP", "ATOM", "Prepaid Top-Up", Color(0xFF0284C7), Icons.Default.PhoneAndroid, "Mobile Number", "e.g. 09791001234", KeyboardType.Phone),
            MyanmarBiller("OOREDOO", "MOBILE_TOPUP", "Ooredoo", "SuperNet Top-Up", Color(0xFFDC2626), Icons.Default.PhoneAndroid, "Mobile Number", "e.g. 09971001234", KeyboardType.Phone),
            MyanmarBiller("MYTEL", "MOBILE_TOPUP", "Mytel", "4G Mobile Top-Up", Color(0xFFEA580C), Icons.Default.PhoneAndroid, "Mobile Number", "e.g. 09691001234", KeyboardType.Phone)
        )
    }

    val utilityBillers = remember {
        listOf(
            MyanmarBiller("YESC_POWER", "BILL_PAYMENT", "YESC Electricity", "Yangon Power Meter", Color(0xFFD97706), Icons.Default.Bolt, "Meter / Consumer No.", "e.g. YESC-4402198", KeyboardType.Text),
            MyanmarBiller("FIBER_NET", "BILL_PAYMENT", "Home Fiber Wi-Fi", "FTTH Broadband Bill", Color(0xFF059669), Icons.Default.Wifi, "Wi-Fi / Subscriber ID", "e.g. FTTH-YGN-88210", KeyboardType.Text)
        )
    }

    var activeTab by remember { mutableStateOf("MOBILE_TOPUP") }
    var selected by remember { mutableStateOf(telecomBillers.first()) }
    var target by remember { mutableStateOf("") }
    var amount by remember { mutableStateOf("5.00") }
    var pin by remember { mutableStateOf("") }
    var showPinDialog by remember { mutableStateOf(false) }

    val quickAmounts = if (activeTab == "MOBILE_TOPUP") listOf("1.00", "5.00", "10.00", "20.00") else listOf("15.00", "30.00", "50.00", "100.00")

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Top-Up & Bill Pay", fontWeight = FontWeight.Bold) },
                navigationIcon = { IconButton(onClick = onBack) { Icon(Icons.AutoMirrored.Filled.ArrowBack, "Back") } }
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
            // Segmented Category Switcher
            Surface(
                shape = RoundedCornerShape(14.dp),
                color = MaterialTheme.colorScheme.surfaceVariant,
                modifier = Modifier.fillMaxWidth()
            ) {
                Row(modifier = Modifier.padding(4.dp)) {
                    CategoryTabButton(
                        title = "Mobile Top-Up",
                        selected = activeTab == "MOBILE_TOPUP",
                        modifier = Modifier.weight(1f)
                    ) {
                        if (activeTab != "MOBILE_TOPUP") {
                            activeTab = "MOBILE_TOPUP"
                            selected = telecomBillers.first()
                            target = ""
                            amount = "5.00"
                        }
                    }
                    CategoryTabButton(
                        title = "Utility & Wi-Fi",
                        selected = activeTab == "BILL_PAYMENT",
                        modifier = Modifier.weight(1f)
                    ) {
                        if (activeTab != "BILL_PAYMENT") {
                            activeTab = "BILL_PAYMENT"
                            selected = utilityBillers.first()
                            target = ""
                            amount = "30.00"
                        }
                    }
                }
            }

            // Provider Cards (2-column grid)
            Text(
                text = if (activeTab == "MOBILE_TOPUP") "Choose Telecom Operator" else "Choose Utility Provider",
                fontWeight = FontWeight.Bold,
                fontSize = 14.sp
            )

            val visibleBillers = if (activeTab == "MOBILE_TOPUP") telecomBillers else utilityBillers
            Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                visibleBillers.chunked(2).forEach { rowItems ->
                    Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
                        rowItems.forEach { biller ->
                            val isChosen = selected.code == biller.code
                            OutlinedCard(
                                modifier = Modifier
                                    .weight(1f)
                                    .clickable {
                                        if (selected.code != biller.code) {
                                            selected = biller
                                            target = ""
                                        }
                                    },
                                shape = RoundedCornerShape(14.dp),
                                border = BorderStroke(
                                    width = if (isChosen) 2.dp else 1.dp,
                                    color = if (isChosen) FortuneGold else MaterialTheme.colorScheme.outlineVariant
                                ),
                                colors = CardDefaults.cardColors(
                                    containerColor = if (isChosen) FortuneGold.copy(alpha = 0.08f) else MaterialTheme.colorScheme.surface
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
                                            .background(biller.accent.copy(alpha = 0.16f)),
                                        contentAlignment = Alignment.Center
                                    ) {
                                        Icon(biller.icon, null, tint = biller.accent, modifier = Modifier.size(20.dp))
                                    }
                                    Column {
                                        Text(biller.title, fontWeight = FontWeight.Bold, fontSize = 13.sp, maxLines = 1)
                                        Text(biller.subtitle, fontSize = 11.sp, color = Color.Gray, maxLines = 1)
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // Payment Details Card
            Card(shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
                Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    OutlinedTextField(
                        value = target,
                        onValueChange = { target = it },
                        label = { Text(selected.fieldLabel) },
                        placeholder = { Text(selected.placeholder) },
                        leadingIcon = { Icon(selected.icon, null, tint = selected.accent) },
                        keyboardOptions = KeyboardOptions(keyboardType = selected.keyboardType),
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )

                    OutlinedTextField(
                        value = amount,
                        onValueChange = { amount = it },
                        label = { Text("Amount (USD)") },
                        prefix = { Text("$ ", fontWeight = FontWeight.Bold) },
                        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal),
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )

                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
                        quickAmounts.forEach { preset ->
                            FilterChip(
                                selected = amount == preset,
                                onClick = { amount = preset },
                                label = { Text("$$preset", fontSize = 12.sp) },
                                modifier = Modifier.weight(1f)
                            )
                        }
                    }
                }
            }

            state.errorMessage?.let {
                Text(it, color = MaterialTheme.colorScheme.error, fontSize = 13.sp)
            }

            Button(
                onClick = { pin = ""; showPinDialog = true },
                enabled = !state.isLoading && target.isNotBlank() && amount.isNotBlank(),
                modifier = Modifier.fillMaxWidth().height(54.dp),
                shape = RoundedCornerShape(14.dp),
                colors = ButtonDefaults.buttonColors(containerColor = FortuneGold)
            ) {
                Text("Pay ${selected.title} • $$amount", color = Color.White, fontWeight = FontWeight.Bold, fontSize = 15.sp)
            }
        }
    }

    if (showPinDialog) {
        AlertDialog(
            onDismissRequest = { if (!state.isLoading) showPinDialog = false },
            title = { Text("Authorize ${selected.title}", fontWeight = FontWeight.Bold) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Text("Paying $$amount for ${selected.title} (${target.trim()}).", fontSize = 13.sp)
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
                        onPay(selected.category, selected.code, target, amount, pin)
                    },
                    enabled = pin.length == 6 && !state.isLoading,
                    colors = ButtonDefaults.buttonColors(containerColor = FortuneEmerald)
                ) { Text("Confirm Pay", color = Color.White) }
            },
            dismissButton = { TextButton(onClick = { showPinDialog = false }) { Text("Cancel") } }
        )
    }
}

@Composable
private fun CategoryTabButton(
    title: String,
    selected: Boolean,
    modifier: Modifier = Modifier,
    onClick: () -> Unit
) {
    Surface(
        modifier = modifier.height(42.dp).clickable(onClick = onClick),
        shape = RoundedCornerShape(10.dp),
        color = if (selected) FortuneNavy else Color.Transparent
    ) {
        Box(contentAlignment = Alignment.Center) {
            Text(
                text = title,
                color = if (selected) Color.White else MaterialTheme.colorScheme.onSurfaceVariant,
                fontWeight = if (selected) FontWeight.Bold else FontWeight.Medium,
                fontSize = 13.sp
            )
        }
    }
}

// BM-09: Fortune QR (MMQR-Style Personal Receive QR)
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun ReceiveQrScreen(state: RetailUiState, onBack: () -> Unit) {
    val dash = state.dashboard
    val accountNo = dash?.accountNumber ?: "0000-0000"
    val fullName = dash?.fullName ?: "Fortune Customer"
    val payload = "FTB|$accountNo|$fullName"
    val qrBitmap = remember(payload) { generateQrBitmap(payload) }
    val clipboard = LocalClipboardManager.current
    var copied by remember { mutableStateOf(false) }

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("My Fortune QR", fontWeight = FontWeight.Bold, color = Color.White) },
                navigationIcon = {
                    IconButton(onClick = onBack) {
                        Icon(Icons.AutoMirrored.Filled.ArrowBack, "Back", tint = Color.White)
                    }
                },
                colors = TopAppBarDefaults.topAppBarColors(containerColor = FortuneNavy)
            )
        }
    ) { padding ->
        Box(
            modifier = Modifier
                .fillMaxSize()
                .background(Brush.verticalGradient(listOf(FortuneNavy, FortuneNavyCard)))
                .padding(padding)
                .padding(22.dp),
            contentAlignment = Alignment.Center
        ) {
            Card(
                shape = RoundedCornerShape(24.dp),
                colors = CardDefaults.cardColors(containerColor = Color.White),
                elevation = CardDefaults.cardElevation(defaultElevation = 8.dp),
                modifier = Modifier.fillMaxWidth()
            ) {
                Column(horizontalAlignment = Alignment.CenterHorizontally) {
                    // Branded Top Ribbon
                    Box(
                        modifier = Modifier
                            .fillMaxWidth()
                            .background(FortuneGold)
                            .padding(vertical = 12.dp),
                        contentAlignment = Alignment.Center
                    ) {
                        Text(
                            "FORTUNE BANK  •  MMQR READY",
                            color = Color.White,
                            fontWeight = FontWeight.Black,
                            letterSpacing = 1.sp,
                            fontSize = 13.sp
                        )
                    }

                    Column(
                        modifier = Modifier.padding(24.dp),
                        horizontalAlignment = Alignment.CenterHorizontally,
                        verticalArrangement = Arrangement.spacedBy(12.dp)
                    ) {
                        Text(fullName, fontWeight = FontWeight.Bold, fontSize = 20.sp, color = FortuneNavy)

                        Surface(
                            shape = RoundedCornerShape(18.dp),
                            border = BorderStroke(2.dp, Color(0xFFE2E8F0)),
                            color = Color.White
                        ) {
                            Box(modifier = Modifier.padding(14.dp)) {
                                qrBitmap?.let {
                                    Image(it, "Receive QR Code", modifier = Modifier.size(210.dp))
                                }
                            }
                        }

                        Surface(
                            color = Color(0xFFF1F5F9),
                            shape = RoundedCornerShape(10.dp)
                        ) {
                            Text(
                                text = "Account # $accountNo",
                                color = FortuneNavy,
                                fontWeight = FontWeight.Bold,
                                fontSize = 15.sp,
                                modifier = Modifier.padding(horizontal = 16.dp, vertical = 8.dp)
                            )
                        }

                        Text(
                            "Scan this code from any Fortune Bank mobile app to transfer funds instantly.",
                            fontSize = 12.sp,
                            color = Color.Gray
                        )

                        Button(
                            onClick = {
                                clipboard.setText(AnnotatedString(accountNo))
                                copied = true
                            },
                            shape = RoundedCornerShape(12.dp),
                            colors = ButtonDefaults.buttonColors(
                                containerColor = if (copied) FortuneEmerald else FortuneNavy
                            ),
                            modifier = Modifier.fillMaxWidth().height(48.dp)
                        ) {
                            Icon(if (copied) Icons.Default.CheckCircle else Icons.Default.ContentCopy, null, tint = Color.White, modifier = Modifier.size(18.dp))
                            Spacer(Modifier.width(8.dp))
                            Text(if (copied) "Account Number Copied" else "Copy Account Number", color = Color.White, fontWeight = FontWeight.Bold)
                        }
                    }
                }
            }
        }
    }
}

private fun generateQrBitmap(text: String, size: Int = 512): ImageBitmap? = runCatching {
    val matrix = QRCodeWriter().encode(text, BarcodeFormat.QR_CODE, size, size)
    val bmp = Bitmap.createBitmap(size, size, Bitmap.Config.ARGB_8888)
    for (x in 0 until size) {
        for (y in 0 until size) {
            bmp.setPixel(x, y, if (matrix[x, y]) AndroidColor.BLACK else AndroidColor.WHITE)
        }
    }
    bmp.asImageBitmap()
}.getOrNull()