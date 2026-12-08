package com.fortunebank.mobile.ui.components

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.AllInclusive
import androidx.compose.material.icons.filled.Lock
import androidx.compose.material.icons.filled.Shield
import androidx.compose.material.icons.filled.Verified
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fortunebank.mobile.ui.theme.*
import java.util.Locale

@Composable
fun AccountLevelCard(
    level: Int,
    dailyUsed: Double,
    dailyLimit: Double,
    singleLimit: Double,
    onActionClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    val isPendingKyc = level <= 0
    val isLevel2 = level >= 2

    val badgeColor = when {
        isPendingKyc -> FortuneRed
        isLevel2 -> FortuneEmerald
        else -> FortuneGold
    }

    val titleText = when {
        isPendingKyc -> "PENDING KYC • LOCKED"
        isLevel2 -> "LEVEL 2 • UNLIMITED"
        else -> "LEVEL 1 • LIMITED"
    }

    val subtitleText = when {
        isPendingKyc -> "Transfers, QR Pay & Bills disabled"
        isLevel2 -> "No single or daily transfer limits"
        else -> String.format(Locale.US, "Max per transfer: $%,.2f", singleLimit)
    }

    val icon = when {
        isPendingKyc -> Icons.Default.Lock
        isLevel2 -> Icons.Default.Verified
        else -> Icons.Default.Shield
    }

    Card(
        modifier = modifier.fillMaxWidth(),
        shape = RoundedCornerShape(18.dp),
        colors = CardDefaults.cardColors(containerColor = FortuneNavyCard)
    ) {
        Column(
            modifier = Modifier.padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(8.dp),
                    modifier = Modifier.weight(1f)
                ) {
                    Icon(
                        imageVector = icon,
                        contentDescription = null,
                        tint = badgeColor,
                        modifier = Modifier.size(22.dp)
                    )
                    Column {
                        Text(
                            text = titleText,
                            color = badgeColor,
                            fontWeight = FontWeight.Bold,
                            fontSize = 13.sp
                        )
                        Text(
                            text = subtitleText,
                            color = Color(0xFF94A3B8),
                            fontSize = 12.sp
                        )
                    }
                }

                if (!isLevel2) {
                    Button(
                        onClick = onActionClick,
                        shape = RoundedCornerShape(10.dp),
                        colors = ButtonDefaults.buttonColors(
                            containerColor = if (isPendingKyc) FortuneRed else FortuneGold
                        ),
                        contentPadding = PaddingValues(horizontal = 12.dp, vertical = 6.dp)
                    ) {
                        Text(
                            text = if (isPendingKyc) "Verify KYC" else "Upgrade LV 2",
                            color = Color.White,
                            fontWeight = FontWeight.Bold,
                            fontSize = 12.sp
                        )
                    }
                }
            }

            when {
                isPendingKyc -> {
                    Surface(
                        color = Color(0xFF331B1E),
                        shape = RoundedCornerShape(10.dp),
                        modifier = Modifier.fillMaxWidth()
                    ) {
                        Text(
                            text = "Account features are locked until Fortune Bank approves your KYC verification.",
                            color = Color(0xFFFCA5A5),
                            fontSize = 12.sp,
                            modifier = Modifier.padding(horizontal = 12.dp, vertical = 8.dp)
                        )
                    }
                }

                isLevel2 -> {
                    Surface(
                        color = Color(0xFF0E2E26),
                        shape = RoundedCornerShape(10.dp),
                        modifier = Modifier.fillMaxWidth()
                    ) {
                        Row(
                            modifier = Modifier.padding(horizontal = 12.dp, vertical = 8.dp),
                            verticalAlignment = Alignment.CenterVertically,
                            horizontalArrangement = Arrangement.spacedBy(8.dp)
                        ) {
                            Icon(
                                imageVector = Icons.Default.AllInclusive,
                                contentDescription = null,
                                tint = FortuneEmerald,
                                modifier = Modifier.size(18.dp)
                            )
                            Text(
                                text = String.format(Locale.US, "Unlimited Access • Spent today: $%,.2f", dailyUsed),
                                color = Color(0xFFA7F3D0),
                                fontWeight = FontWeight.SemiBold,
                                fontSize = 12.sp
                            )
                        }
                    }
                }

                else -> {
                    val progress = if (dailyLimit > 0.0) (dailyUsed / dailyLimit).toFloat().coerceIn(0f, 1f) else 0f
                    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween
                        ) {
                            Text("Daily Outgoing Limit", color = Color(0xFFCBD5E1), fontSize = 12.sp)
                            Text(
                                text = String.format(Locale.US, "$%,.2f / $%,.2f", dailyUsed, dailyLimit),
                                color = Color.White,
                                fontWeight = FontWeight.SemiBold,
                                fontSize = 12.sp
                            )
                        }

                        LinearProgressIndicator(
                            progress = { progress },
                            modifier = Modifier
                                .fillMaxWidth()
                                .height(8.dp)
                                .clip(RoundedCornerShape(4.dp)),
                            color = FortuneGold,
                            trackColor = Color(0xFF1E293B)
                        )
                    }
                }
            }
        }
    }
}