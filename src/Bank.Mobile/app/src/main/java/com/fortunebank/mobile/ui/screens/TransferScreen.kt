package com.fortunebank.mobile.ui.screens

import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.filled.QrCodeScanner
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fortunebank.mobile.ui.theme.FortuneEmerald
import com.fortunebank.mobile.ui.theme.FortuneGold
import com.fortunebank.mobile.viewmodel.RetailUiState
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import com.fortunebank.mobile.ui.PortraitCaptureActivity

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun TransferScreen(
    state: RetailUiState,
    onBack: () -> Unit,
    onLookup: (String) -> Unit,
    onConfirmTransfer: (toAccount: String, amount: String, description: String, pin: String) -> Unit,
    onQrScanned: (String) -> Unit
) {
    var recipientAcc by remember { mutableStateOf(state.scannedAccountNumber) }
    var amountText by remember { mutableStateOf("") }
    var description by remember { mutableStateOf("P2P Transfer") }
    var showPinDialog by remember { mutableStateOf(false) }
    var pinInput by remember { mutableStateOf("") }

    LaunchedEffect(state.scannedAccountNumber) {
        if (state.scannedAccountNumber.isNotBlank()) {
            recipientAcc = state.scannedAccountNumber
        }
    }

    val qrLauncher = rememberLauncherForActivityResult(ScanContract()) { result ->
        val contents = result.contents
        if (!contents.isNullOrBlank()) {
            onQrScanned(contents)
        }
    }

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Send Money (P2P)", fontWeight = FontWeight.Bold) },
                navigationIcon = { IconButton(onClick = onBack) { Icon(Icons.AutoMirrored.Filled.ArrowBack, "Back") } }
            )
        }
    ) { padding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(padding)
                .padding(20.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp)
        ) {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedTextField(
                    value = recipientAcc,
                    onValueChange = { recipientAcc = it },
                    label = { Text("Recipient Account #") },
                    placeholder = { Text("e.g. 1000-0002") },
                    trailingIcon = {
                        IconButton(onClick = {
                            val options = ScanOptions().apply {
                                setCaptureActivity(PortraitCaptureActivity::class.java)
                                setDesiredBarcodeFormats(ScanOptions.QR_CODE)
                                setOrientationLocked(true)
                                setBeepEnabled(false)
                                setPrompt("Align the QR code inside the square")
                            }
                            qrLauncher.launch(options)
                        }) {
                            Icon(Icons.Default.QrCodeScanner, "Scan QR")
                        }
                    },
                    singleLine = true,
                    modifier = Modifier.weight(1f)
                )
                Button(
                    onClick = { onLookup(recipientAcc) },
                    enabled = !state.isLoading && recipientAcc.isNotBlank(),
                    modifier = Modifier.height(56.dp),
                    shape = RoundedCornerShape(10.dp)
                ) {
                    Text("Verify")
                }
            }

            state.verifiedRecipient?.let { rec ->
                Card(
                    colors = CardDefaults.cardColors(
                        containerColor = if (rec.isActive) Color(0xFFDCFCE7) else Color(0xFFFEE2E2)
                    ),
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Column(Modifier.padding(14.dp)) {
                        Text(
                            text = if (rec.isActive) "Verified Recipient" else "Account Inactive",
                            fontSize = 11.sp,
                            fontWeight = FontWeight.Bold,
                            color = if (rec.isActive) FortuneEmerald else MaterialTheme.colorScheme.error
                        )
                        Text("${rec.maskedFullName} (${rec.accountNumber})", fontWeight = FontWeight.Bold, fontSize = 16.sp, color = Color(0xFF0F172A))
                    }
                }
            }

            OutlinedTextField(
                value = amountText,
                onValueChange = { amountText = it },
                label = { Text("Amount (USD)") },
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal),
                singleLine = true,
                modifier = Modifier.fillMaxWidth()
            )

            OutlinedTextField(
                value = description,
                onValueChange = { description = it },
                label = { Text("Note / Description") },
                singleLine = true,
                modifier = Modifier.fillMaxWidth()
            )

            state.pendingIdempotencyKey?.let { key ->
                Text("Protection Key: ${key.take(18)}...", fontSize = 11.sp, color = Color.Gray)
            }

            state.errorMessage?.let {
                Text(it, color = MaterialTheme.colorScheme.error, fontSize = 13.sp)
            }

            Spacer(Modifier.weight(1f))

            Button(
                onClick = {
                    pinInput = ""
                    showPinDialog = true
                },
                enabled = !state.isLoading && state.verifiedRecipient?.isActive == true && amountText.isNotBlank(),
                modifier = Modifier.fillMaxWidth().height(54.dp),
                shape = RoundedCornerShape(14.dp),
                colors = ButtonDefaults.buttonColors(containerColor = FortuneGold)
            ) {
                Text("Continue to 6-Digit PIN", color = Color.White, fontWeight = FontWeight.Bold)
            }
        }
    }

    // BM-04: 6-Digit Transaction PIN Confirmation Dialog
    if (showPinDialog) {
        AlertDialog(
            onDismissRequest = { if (!state.isLoading) showPinDialog = false },
            title = { Text("Authorize Transfer", fontWeight = FontWeight.Bold) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Text("Sending $$amountText to ${state.verifiedRecipient?.maskedFullName} ($recipientAcc).")
                    OutlinedTextField(
                        value = pinInput,
                        onValueChange = { if (it.length <= 6 && it.all(Char::isDigit)) pinInput = it },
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
                        onConfirmTransfer(recipientAcc, amountText, description, pinInput)
                    },
                    enabled = pinInput.length == 6 && !state.isLoading,
                    colors = ButtonDefaults.buttonColors(containerColor = FortuneEmerald)
                ) {
                    Text("Confirm & Send", color = Color.White)
                }
            },
            dismissButton = {
                TextButton(onClick = { showPinDialog = false }) { Text("Cancel") }
            }
        )
    }
}