package com.fortunebank.mobile.ui.screens

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.net.Uri
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.Logout
import androidx.compose.material.icons.automirrored.filled.Send
import androidx.compose.material.icons.filled.Bolt
import androidx.compose.material.icons.filled.CameraAlt
import androidx.compose.material.icons.filled.CardGiftcard
import androidx.compose.material.icons.filled.CurrencyExchange
import androidx.compose.material.icons.filled.GridView
import androidx.compose.material.icons.filled.History
import androidx.compose.material.icons.filled.Home
import androidx.compose.material.icons.filled.Image
import androidx.compose.material.icons.filled.Person
import androidx.compose.material.icons.filled.QrCode2
import androidx.compose.material.icons.filled.QrCodeScanner
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material.icons.filled.SupportAgent
import androidx.compose.material.icons.filled.Visibility
import androidx.compose.material.icons.filled.VisibilityOff
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fortunebank.mobile.data.model.TransactionItemDto
import com.fortunebank.mobile.ui.theme.*
import com.fortunebank.mobile.viewmodel.RetailUiState
import com.google.zxing.BinaryBitmap
import com.google.zxing.DecodeHintType
import com.google.zxing.MultiFormatReader
import com.google.zxing.RGBLuminanceSource
import com.google.zxing.common.HybridBinarizer
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import java.text.NumberFormat
import java.util.Locale
import com.fortunebank.mobile.ui.components.AccountLevelCard
import com.journeyapps.barcodescanner.CaptureActivity
import com.fortunebank.mobile.ui.PortraitCaptureActivity

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun DashboardScreen(
    state: RetailUiState,
    onRefresh: () -> Unit,
    onToggleHideBalance: () -> Unit,
    onOpenTransfer: () -> Unit,
    onOpenTransactions: () -> Unit,
    onOpenProfile: () -> Unit,
    onOpenBillPay: () -> Unit,
    onOpenReceiveQr: () -> Unit,
    onOpenSupport: () -> Unit,
    onOpenRates: () -> Unit,
    onOpenGiftCards: () -> Unit,
    onOpenMoreServices: () -> Unit,
    onQrScanned: (String) -> Unit,
    onLogout: () -> Unit
) {
    val dash = state.dashboard
    val context = LocalContext.current
    val currency = NumberFormat.getCurrencyInstance(Locale.US)

    var showQrSheet by remember { mutableStateOf(false) }
    var galleryError by remember { mutableStateOf<String?>(null) }

    val qrCameraLauncher = rememberLauncherForActivityResult(ScanContract()) { result ->
        val contents = result.contents
        if (!contents.isNullOrBlank()) {
            galleryError = null
            onQrScanned(contents)
        }
    }

    val qrGalleryLauncher = rememberLauncherForActivityResult(ActivityResultContracts.PickVisualMedia()) { uri ->
        if (uri != null) {
            val decoded = decodeQrFromUri(context, uri)
            if (!decoded.isNullOrBlank()) {
                galleryError = null
                onQrScanned(decoded)
            } else {
                galleryError = "No QR code found in the selected gallery image."
            }
        }
    }

    Scaffold(
        topBar = {
            TopAppBar(
                title = {
                    Column {
                        Text("Fortune Bank", fontWeight = FontWeight.Bold, fontSize = 18.sp)
                        Text(dash?.fullName ?: "Loading...", fontSize = 12.sp, color = Color.Gray)
                    }
                },
                actions = {
                    IconButton(onClick = onOpenSupport) {
                        Icon(Icons.Default.SupportAgent, "Live Support Chat")
                    }
                    IconButton(onClick = onRefresh) {
                        Icon(Icons.Default.Refresh, "Refresh")
                    }
                    IconButton(onClick = onLogout) {
                        Icon(Icons.AutoMirrored.Filled.Logout, "Sign Out")
                    }
                }
            )
        },
        bottomBar = {
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .navigationBarsPadding(),
                contentAlignment = Alignment.BottomCenter
            ) {
                Surface(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(top = 24.dp),
                    tonalElevation = 8.dp,
                    shadowElevation = 12.dp,
                    color = MaterialTheme.colorScheme.surface,
                    shape = RoundedCornerShape(topStart = 20.dp, topEnd = 20.dp)
                ) {
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .height(66.dp)
                            .padding(horizontal = 6.dp),
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.SpaceAround
                    ) {
                        BottomBarItem(
                            label = "Home",
                            icon = Icons.Default.Home,
                            selected = true,
                            onClick = onRefresh
                        )
                        BottomBarItem(
                            label = "FX Rates",
                            icon = Icons.Default.CurrencyExchange,
                            selected = false,
                            onClick = onOpenRates
                        )
                        Spacer(modifier = Modifier.width(68.dp))
                        BottomBarItem(
                            label = "Gift Cards",
                            icon = Icons.Default.CardGiftcard,
                            selected = false,
                            onClick = onOpenGiftCards
                        )
                        BottomBarItem(
                            label = "More",
                            icon = Icons.Default.GridView,
                            selected = false,
                            onClick = onOpenMoreServices
                        )
                    }
                }

                // Floating Center QR Button raised slightly above bottom bar
                Column(
                    horizontalAlignment = Alignment.CenterHorizontally,
                    modifier = Modifier.align(Alignment.TopCenter)
                ) {
                    FloatingActionButton(
                        onClick = {
                            galleryError = null
                            showQrSheet = true
                        },
                        shape = CircleShape,
                        containerColor = FortuneGold,
                        contentColor = Color.White,
                        elevation = FloatingActionButtonDefaults.elevation(defaultElevation = 8.dp),
                        modifier = Modifier
                            .size(62.dp)
                            .border(4.dp, MaterialTheme.colorScheme.background, CircleShape)
                    ) {
                        Icon(
                            imageVector = Icons.Default.QrCodeScanner,
                            contentDescription = "Scan or Show QR",
                            modifier = Modifier.size(30.dp)
                        )
                    }
                    Spacer(Modifier.height(2.dp))
                    Text(
                        text = "Scan QR",
                        fontSize = 10.sp,
                        fontWeight = FontWeight.Bold,
                        color = FortuneGold
                    )
                }
            }
        }
    ) { padding ->

        LazyColumn(
            modifier = Modifier
                .fillMaxSize()
                .padding(padding)
                .padding(horizontal = 16.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp)
        ) {
            item {
                // Midnight Navy Virtual Card
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .background(
                            Brush.linearGradient(listOf(FortuneNavy, FortuneNavyCard)),
                            RoundedCornerShape(20.dp)
                        )
                        .padding(22.dp)
                ) {
                    Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Text(
                                "AVAILABLE BALANCE",
                                color = Color(0xFF94A3B8),
                                fontSize = 11.sp,
                                fontWeight = FontWeight.SemiBold
                            )

                            val badgeColor = when (dash?.accountStatus) {
                                "ACTIVE" -> FortuneEmerald
                                "FROZEN" -> FortuneRed
                                else -> FortuneGold
                            }

                            Surface(color = badgeColor, shape = RoundedCornerShape(12.dp)) {
                                Text(
                                    text = dash?.accountStatus ?: "LOADING",
                                    color = Color.White,
                                    fontSize = 11.sp,
                                    fontWeight = FontWeight.Bold,
                                    modifier = Modifier.padding(horizontal = 10.dp, vertical = 3.dp)
                                )
                            }
                        }

                        Row(
                            verticalAlignment = Alignment.CenterVertically,
                            horizontalArrangement = Arrangement.spacedBy(8.dp)
                        ) {
                            Text(
                                text = when {
                                    dash == null -> "—"
                                    state.hideBalance -> "$ ••••••"
                                    else -> currency.format(dash.balance)
                                },
                                color = Color.White,
                                fontSize = 32.sp,
                                fontWeight = FontWeight.Bold
                            )

                            IconButton(onClick = onToggleHideBalance) {
                                Icon(
                                    imageVector = if (state.hideBalance) Icons.Default.Visibility else Icons.Default.VisibilityOff,
                                    contentDescription = "Toggle balance visibility",
                                    tint = Color(0xFFCBD5E1)
                                )
                            }
                        }

                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween
                        ) {
                            Text(
                                "Acct # ${dash?.accountNumber ?: "—"}",
                                color = Color(0xFFFBBF24),
                                fontWeight = FontWeight.SemiBold,
                                fontSize = 13.sp
                            )
                            Text(
                                "KYC: ${dash?.kycStatus ?: "—"}",
                                color = Color(0xFFCBD5E1),
                                fontSize = 12.sp
                            )
                        }
                    }
                }
            }

            // Account verification level and transfer limits.
            // Replace these demo values with values returned by your API.
            item {
                val isActiveKyc = dash?.kycStatus.equals("APPROVED", ignoreCase = true) &&
                        dash?.accountStatus.equals("ACTIVE", ignoreCase = true)
                val tier = dash?.tier
                val resolvedLevel = when {
                    tier != null -> tier.level
                    isActiveKyc -> 1
                    else -> 0
                }

                AccountLevelCard(
                    level = resolvedLevel,
                    dailyUsed = tier?.dailyUsed ?: 0.0,
                    dailyLimit = tier?.dailyTransferLimit ?: if (resolvedLevel == 1) 500.0 else 0.0,
                    singleLimit = tier?.singleTransferLimit ?: if (resolvedLevel == 1) 250.0 else 0.0,
                    onActionClick = onOpenProfile
                )
            }

            if (dash != null && dash.accountStatus != "ACTIVE") {
                item {
                    Card(colors = CardDefaults.cardColors(containerColor = Color(0xFFFEF3C7))) {
                        Text(
                            text = if (dash.accountStatus == "FROZEN")
                                "Your account is currently FROZEN by Compliance. Outgoing transfers are disabled."
                            else
                                "Your account is PENDING_KYC. Visit a Fortune Bank branch to activate outgoing transfers.",
                            color = Color(0xFF92400E),
                            fontSize = 13.sp,
                            modifier = Modifier.padding(14.dp)
                        )
                    }
                }
            }

            // Primary Actions Row
            item {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(12.dp)
                ) {
                    Button(
                        onClick = onOpenTransfer,
                        enabled = dash?.accountStatus == "ACTIVE",
                        modifier = Modifier.weight(1f).height(52.dp),
                        shape = RoundedCornerShape(14.dp),
                        colors = ButtonDefaults.buttonColors(containerColor = FortuneGold)
                    ) {
                        Icon(Icons.AutoMirrored.Filled.Send, null, tint = Color.White)
                        Spacer(Modifier.width(8.dp))
                        Text("Send Money", color = Color.White, fontWeight = FontWeight.Bold)
                    }

                    OutlinedButton(
                        onClick = onOpenTransactions,
                        modifier = Modifier.weight(1f).height(52.dp),
                        shape = RoundedCornerShape(14.dp)
                    ) {
                        Icon(Icons.Default.History, null)
                        Spacer(Modifier.width(8.dp))
                        Text("Statement", fontWeight = FontWeight.SemiBold)
                    }
                }
            }

            // Quick Services Grid Row 1
            item {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    QuickActionTile(
                        title = "Top-Up & Bills",
                        icon = Icons.Default.Bolt,
                        accent = FortuneGold,
                        enabled = dash?.accountStatus == "ACTIVE" && dash.kycStatus.equals("APPROVED", ignoreCase = true),
                        modifier = Modifier.weight(1f),
                        onClick = onOpenBillPay
                    )
                    QuickActionTile(
                        title = "Receive QR",
                        icon = Icons.Default.QrCode2,
                        accent = FortuneEmerald,
                        enabled = true,
                        modifier = Modifier.weight(1f),
                        onClick = onOpenReceiveQr
                    )
                    QuickActionTile(
                        title = "Profile & KYC",
                        icon = Icons.Default.Person,
                        accent = MaterialTheme.colorScheme.primary,
                        enabled = true,
                        modifier = Modifier.weight(1f),
                        onClick = onOpenProfile
                    )
                }
            }

            // Quick Services Grid Row 2 (Live FX, Gift Cards, More)
            item {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    QuickActionTile(
                        title = "Live FX Rates",
                        icon = Icons.Default.CurrencyExchange,
                        accent = Color(0xFF38BDF8),
                        enabled = true,
                        modifier = Modifier.weight(1f),
                        onClick = onOpenRates
                    )
                    QuickActionTile(
                        title = "Gift Cards",
                        icon = Icons.Default.CardGiftcard,
                        accent = Color(0xFFA855F7),
                        enabled = dash?.accountStatus == "ACTIVE" && dash.kycStatus.equals("APPROVED", ignoreCase = true),
                        modifier = Modifier.weight(1f),
                        onClick = onOpenGiftCards
                    )
                    QuickActionTile(
                        title = "More Services",
                        icon = Icons.Default.GridView,
                        accent = Color(0xFF14B8A6),
                        enabled = true,
                        modifier = Modifier.weight(1f),
                        onClick = onOpenMoreServices
                    )
                }
            }

            galleryError?.let { err ->
                item {
                    Card(colors = CardDefaults.cardColors(containerColor = Color(0xFFFEE2E2))) {
                        Text(err, color = FortuneRed, fontSize = 13.sp, modifier = Modifier.padding(12.dp))
                    }
                }
            }

            state.errorMessage?.let { err ->
                item {
                    Text(err, color = MaterialTheme.colorScheme.error, fontSize = 13.sp)
                }
            }

            item {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Text("Recent Activity", fontWeight = FontWeight.Bold, fontSize = 16.sp)
                    TextButton(onClick = onOpenTransactions) { Text("View All") }
                }
            }

            val recent = dash?.recentTransactions.orEmpty()
            if (recent.isEmpty()) {
                item {
                    Card(modifier = Modifier.fillMaxWidth()) {
                        Text(
                            "No transactions yet. Visit a Fortune Bank teller counter to make your first cash deposit.",
                            modifier = Modifier.padding(18.dp),
                            color = Color.Gray,
                            fontSize = 13.sp
                        )
                    }
                }
            } else {
                items(recent) { tx -> TransactionRowCard(tx) }
            }

            item { Spacer(Modifier.height(16.dp)) }
        }
    }

    // Center Floating Button QR Picker Sheet (Camera + Gallery + Receive QR)
    if (showQrSheet) {
        ModalBottomSheet(onDismissRequest = { showQrSheet = false }) {
            Column(
                modifier = Modifier
                    .fillMaxWidth()
                    .padding(horizontal = 20.dp)
                    .padding(bottom = 28.dp),
                verticalArrangement = Arrangement.spacedBy(12.dp)
            ) {
                Text("Fortune QR Pay", fontWeight = FontWeight.Bold, fontSize = 18.sp)
                Text("Scan any Fortune Bank QR code to pay instantly.", fontSize = 13.sp, color = Color.Gray)

                val canPay = dash?.accountStatus == "ACTIVE"

                QrSheetOptionCard(
                    title = "Scan with Camera",
                    subtitle = "Point your camera at a Fortune QR code",
                    icon = Icons.Default.CameraAlt,
                    accent = FortuneGold,
                    enabled = canPay
                ) {
                    showQrSheet = false
                    val options = ScanOptions().apply {
                        setCaptureActivity(PortraitCaptureActivity::class.java)
                        setDesiredBarcodeFormats(ScanOptions.QR_CODE)
                        setOrientationLocked(true)
                        setBeepEnabled(false)
                        setPrompt("Align the QR code inside the square")
                    }
                    qrCameraLauncher.launch(options)
                }

                QrSheetOptionCard(
                    title = "Choose QR from Gallery",
                    subtitle = "Select a saved QR screenshot or photo",
                    icon = Icons.Default.Image,
                    accent = Color(0xFF38BDF8),
                    enabled = canPay
                ) {
                    showQrSheet = false
                    qrGalleryLauncher.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly))
                }

                QrSheetOptionCard(
                    title = "Show My Receive QR",
                    subtitle = "Let others scan your personal MMQR card",
                    icon = Icons.Default.QrCode2,
                    accent = FortuneEmerald,
                    enabled = true
                ) {
                    showQrSheet = false
                    onOpenReceiveQr()
                }
            }
        }
    }
}

@Composable
private fun BottomBarItem(
    label: String,
    icon: ImageVector,
    selected: Boolean,
    onClick: () -> Unit
) {
    val tint = if (selected) FortuneGold else MaterialTheme.colorScheme.onSurfaceVariant
    Column(
        modifier = Modifier
            .clip(RoundedCornerShape(10.dp))
            .clickable(onClick = onClick)
            .padding(horizontal = 10.dp, vertical = 6.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(2.dp)
    ) {
        Icon(icon, contentDescription = label, tint = tint, modifier = Modifier.size(22.dp))
        Text(
            text = label,
            fontSize = 10.sp,
            fontWeight = if (selected) FontWeight.Bold else FontWeight.Medium,
            color = tint,
            maxLines = 1
        )
    }
}

@Composable
private fun QrSheetOptionCard(
    title: String,
    subtitle: String,
    icon: ImageVector,
    accent: Color,
    enabled: Boolean,
    onClick: () -> Unit
) {
    OutlinedCard(
        modifier = Modifier
            .fillMaxWidth()
            .alpha(if (enabled) 1f else 0.45f)
            .clickable(enabled = enabled, onClick = onClick),
        shape = RoundedCornerShape(14.dp),
        border = BorderStroke(1.dp, MaterialTheme.colorScheme.outlineVariant)
    ) {
        Row(
            modifier = Modifier.padding(14.dp),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(14.dp)
        ) {
            Box(
                modifier = Modifier
                    .size(44.dp)
                    .clip(CircleShape)
                    .background(accent.copy(alpha = 0.16f)),
                contentAlignment = Alignment.Center
            ) {
                Icon(icon, null, tint = accent, modifier = Modifier.size(22.dp))
            }
            Column {
                Text(title, fontWeight = FontWeight.Bold, fontSize = 15.sp)
                Text(subtitle, fontSize = 12.sp, color = Color.Gray)
            }
        }
    }
}

@Composable
fun TransactionRowCard(tx: TransactionItemDto) {
    val isCredit = tx.entryType.equals("CREDIT", ignoreCase = true)
    val currency = NumberFormat.getCurrencyInstance(Locale.US)

    Card(shape = RoundedCornerShape(12.dp), modifier = Modifier.fillMaxWidth()) {
        Row(
            modifier = Modifier.padding(14.dp).fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                Text(tx.description.ifBlank { tx.txType }, fontWeight = FontWeight.SemiBold, fontSize = 14.sp)
                Text("${tx.txType} • ${tx.referenceCode}", fontSize = 11.sp, color = Color.Gray)
            }
            Text(
                text = "${if (isCredit) "+" else "-"}${currency.format(tx.amount)}",
                fontWeight = FontWeight.Bold,
                fontSize = 15.sp,
                color = if (isCredit) FortuneEmerald else FortuneRed
            )
        }
    }
}

@Composable
private fun QuickActionTile(
    title: String,
    icon: ImageVector,
    accent: Color,
    enabled: Boolean,
    modifier: Modifier = Modifier,
    onClick: () -> Unit
) {
    OutlinedCard(
        modifier = modifier
            .heightIn(min = 96.dp)
            .alpha(if (enabled) 1f else 0.45f)
            .clickable(enabled = enabled, onClick = onClick),
        shape = RoundedCornerShape(14.dp),
        border = BorderStroke(1.dp, MaterialTheme.colorScheme.outlineVariant),
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface)
    ) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 8.dp, vertical = 12.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
            verticalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            Box(
                modifier = Modifier
                    .size(40.dp)
                    .clip(CircleShape)
                    .background(accent.copy(alpha = 0.14f)),
                contentAlignment = Alignment.Center
            ) {
                Icon(icon, contentDescription = title, tint = accent, modifier = Modifier.size(22.dp))
            }
            Text(
                text = title,
                fontSize = 12.sp,
                lineHeight = 14.sp,
                fontWeight = FontWeight.SemiBold,
                textAlign = TextAlign.Center,
                maxLines = 2,
                overflow = TextOverflow.Ellipsis
            )
        }
    }
}

internal fun decodeQrFromUri(context: Context, uri: Uri): String? = runCatching {
    val stream = context.contentResolver.openInputStream(uri) ?: return null
    val opts = BitmapFactory.Options().apply { inPreferredConfig = Bitmap.Config.ARGB_8888 }
    val raw = BitmapFactory.decodeStream(stream, null, opts)
    stream.close()
    if (raw == null) return null

    val maxDim = 1024f
    val scale = minOf(maxDim / raw.width, maxDim / raw.height, 1f)
    val bmp = if (scale < 1f) {
        Bitmap.createScaledBitmap(
            raw,
            (raw.width * scale).toInt().coerceAtLeast(1),
            (raw.height * scale).toInt().coerceAtLeast(1),
            true
        )
    } else {
        raw
    }

    val width = bmp.width
    val height = bmp.height
    val pixels = IntArray(width * height)
    bmp.getPixels(pixels, 0, width, 0, 0, width, height)

    val source = RGBLuminanceSource(width, height, pixels)
    val binaryBitmap = BinaryBitmap(HybridBinarizer(source))
    val hints = mapOf(DecodeHintType.TRY_HARDER to true)
    MultiFormatReader().decode(binaryBitmap, hints).text
}.getOrNull()
