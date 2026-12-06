package com.fortunebank.mobile.ui.screens

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.CheckCircle
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fortunebank.mobile.data.model.TransferReceiptResponse
import com.fortunebank.mobile.ui.theme.FortuneEmerald
import com.fortunebank.mobile.ui.theme.FortuneNavy
import java.text.NumberFormat
import java.util.Locale

@Composable
fun ReceiptScreen(receipt: TransferReceiptResponse?, onDone: () -> Unit) {
    val currency = NumberFormat.getCurrencyInstance(Locale.US)

    Column(
        modifier = Modifier.fillMaxSize().padding(24.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.Center
    ) {
        Icon(Icons.Default.CheckCircle, null, tint = FortuneEmerald, modifier = Modifier.size(72.dp))
        Spacer(Modifier.height(12.dp))
        Text("Transfer Successful", fontSize = 22.sp, fontWeight = FontWeight.Bold)
        Text(receipt?.bankName ?: "Fortune Bank", color = Color.Gray, fontSize = 13.sp)

        Spacer(Modifier.height(20.dp))

        if (receipt != null) {
            Card(shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
                Column(Modifier.padding(20.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    ReceiptRow("Reference", receipt.referenceCode)
                    ReceiptRow("Amount Sent", currency.format(receipt.amount))
                    ReceiptRow("From Account", receipt.fromAccountNumber)
                    ReceiptRow("To Account", receipt.toAccountNumber)
                    ReceiptRow("Description", receipt.description)
                    HorizontalDivider()
                    ReceiptRow("New Balance", currency.format(receipt.senderNewBalance))
                }
            }
        }

        Spacer(Modifier.height(28.dp))

        Button(
            onClick = onDone,
            modifier = Modifier.fillMaxWidth().height(52.dp),
            shape = RoundedCornerShape(14.dp),
            colors = ButtonDefaults.buttonColors(containerColor = FortuneNavy)
        ) {
            Text("Back to Dashboard", color = Color.White, fontWeight = FontWeight.Bold)
        }
    }
}

@Composable
private fun ReceiptRow(label: String, value: String) {
    Row(modifier = Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
        Text(label, color = Color.Gray, fontSize = 13.sp)
        Text(value, fontWeight = FontWeight.SemiBold, fontSize = 13.sp)
    }
}