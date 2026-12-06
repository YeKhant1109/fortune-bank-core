package com.fortunebank.mobile.ui.screens

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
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
import androidx.compose.material.icons.filled.History
import androidx.compose.material.icons.filled.Person
import androidx.compose.material.icons.filled.QrCode2
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material.icons.filled.Visibility
import androidx.compose.material.icons.filled.VisibilityOff
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fortunebank.mobile.data.model.TransactionItemDto
import com.fortunebank.mobile.ui.theme.*
import com.fortunebank.mobile.viewmodel.RetailUiState
import java.text.NumberFormat
import java.util.Locale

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
    onLogout: () -> Unit
) {
    val dash = state.dashboard
    val currency = NumberFormat.getCurrencyInstance(Locale.US)

    Scaffold(
        topBar = {
            TopAppBar(
                title = {
                    Column {
                        Text(
                            "Fortune Bank",
                            fontWeight = FontWeight.Bold,
                            fontSize = 18.sp
                        )
                        Text(
                            dash?.fullName ?: "Loading...",
                            fontSize = 12.sp,
                            color = Color.Gray
                        )
                    }
                },
                actions = {
                    IconButton(onClick = onRefresh) {
                        Icon(Icons.Default.Refresh, "Refresh")
                    }
                    IconButton(onClick = onLogout) {
                        Icon(Icons.AutoMirrored.Filled.Logout, "Sign Out")
                    }
                }
            )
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
                // Premium Midnight Navy Virtual Card
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .background(
                            Brush.linearGradient(
                                listOf(FortuneNavy, FortuneNavyCard)
                            ),
                            RoundedCornerShape(20.dp)
                        )
                        .padding(22.dp)
                ) {
                    Column(
                        verticalArrangement = Arrangement.spacedBy(10.dp)
                    ) {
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

                            Surface(
                                color = badgeColor,
                                shape = RoundedCornerShape(12.dp)
                            ) {
                                Text(
                                    text = dash?.accountStatus ?: "LOADING",
                                    color = Color.White,
                                    fontSize = 11.sp,
                                    fontWeight = FontWeight.Bold,
                                    modifier = Modifier.padding(
                                        horizontal = 10.dp,
                                        vertical = 3.dp
                                    )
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
                                    imageVector = if (state.hideBalance)
                                        Icons.Default.Visibility
                                    else
                                        Icons.Default.VisibilityOff,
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

            // Status / KYC Warning Banner
            if (dash != null && dash.accountStatus != "ACTIVE") {
                item {
                    Card(
                        colors = CardDefaults.cardColors(
                            containerColor = Color(0xFFFEF3C7)
                        )
                    ) {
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

            // First Quick Action Row
            item {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(12.dp)
                ) {
                    Button(
                        onClick = onOpenTransfer,
                        enabled = dash?.accountStatus == "ACTIVE",
                        modifier = Modifier
                            .weight(1f)
                            .height(52.dp),
                        shape = RoundedCornerShape(14.dp),
                        colors = ButtonDefaults.buttonColors(
                            containerColor = FortuneGold
                        )
                    ) {
                        Icon(
                            Icons.AutoMirrored.Filled.Send,
                            null,
                            tint = Color.White
                        )
                        Spacer(Modifier.width(8.dp))
                        Text(
                            "Send Money",
                            color = Color.White,
                            fontWeight = FontWeight.Bold
                        )
                    }

                    OutlinedButton(
                        onClick = onOpenTransactions,
                        modifier = Modifier
                            .weight(1f)
                            .height(52.dp),
                        shape = RoundedCornerShape(14.dp)
                    ) {
                        Icon(Icons.Default.History, null)
                        Spacer(Modifier.width(8.dp))
                        Text(
                            "Statement",
                            fontWeight = FontWeight.SemiBold
                        )
                    }
                }
            }

            // Second Quick Action Row (Myanmar Services & KYC)
            item {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(10.dp)
                ) {
                    QuickActionTile(
                        title = "Top-Up & Bills",
                        icon = Icons.Default.Bolt,
                        accent = FortuneGold,
                        enabled = dash?.accountStatus == "ACTIVE",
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

            // Error Message
            state.errorMessage?.let { err ->
                item {
                    Text(
                        err,
                        color = MaterialTheme.colorScheme.error,
                        fontSize = 13.sp
                    )
                }
            }

            // Recent Activity Header
            item {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Text(
                        "Recent Activity",
                        fontWeight = FontWeight.Bold,
                        fontSize = 16.sp
                    )
                    TextButton(onClick = onOpenTransactions) {
                        Text("View All")
                    }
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
                items(recent) { tx ->
                    TransactionRowCard(tx)
                }
            }

            item {
                Spacer(Modifier.height(16.dp))
            }
        }
    }
}

@Composable
fun TransactionRowCard(tx: TransactionItemDto) {
    val isCredit = tx.entryType.equals("CREDIT", ignoreCase = true)
    val currency = NumberFormat.getCurrencyInstance(Locale.US)

    Card(
        shape = RoundedCornerShape(12.dp),
        modifier = Modifier.fillMaxWidth()
    ) {
        Row(
            modifier = Modifier
                .padding(14.dp)
                .fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically
        ) {
            Column(
                modifier = Modifier.weight(1f),
                verticalArrangement = Arrangement.spacedBy(2.dp)
            ) {
                Text(
                    tx.description.ifBlank { tx.txType },
                    fontWeight = FontWeight.SemiBold,
                    fontSize = 14.sp
                )
                Text(
                    "${tx.txType} • ${tx.referenceCode}",
                    fontSize = 11.sp,
                    color = Color.Gray
                )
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
                Icon(
                    imageVector = icon,
                    contentDescription = title,
                    tint = accent,
                    modifier = Modifier.size(22.dp)
                )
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