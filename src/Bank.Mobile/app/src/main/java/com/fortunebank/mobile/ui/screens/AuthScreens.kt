package com.fortunebank.mobile.ui.screens

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fortunebank.mobile.ui.theme.FortuneGold
import com.fortunebank.mobile.ui.theme.FortuneNavy
import com.fortunebank.mobile.viewmodel.RetailUiState
import androidx.compose.foundation.Image
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.draw.clip
import com.fortunebank.mobile.R

@Composable
fun LoginScreen(
    state: RetailUiState,
    onLogin: (baseUrl: String, emailOrPhone: String, password: String) -> Unit,
    onGoRegister: () -> Unit
) {
    var baseUrl by remember(state.apiBaseUrl) { mutableStateOf(state.apiBaseUrl) }
    var emailOrPhone by remember { mutableStateOf("alice@example.com") }
    var password by remember { mutableStateOf("Password123!") }
    var showServerField by remember { mutableStateOf(false) }

    Box(
        modifier = Modifier
            .fillMaxSize()
            .background(FortuneNavy)
            .padding(24.dp),
        contentAlignment = Alignment.Center
    ) {
        Card(
            shape = RoundedCornerShape(20.dp),
            colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surface),
            modifier = Modifier.fillMaxWidth()
        ) {
            Column(
                modifier = Modifier
                    .padding(24.dp)
                    .verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(14.dp)
            ) {
                Column(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalAlignment = Alignment.CenterHorizontally,
                    verticalArrangement = Arrangement.spacedBy(8.dp)
                ) {
                    Image(
                        painter = painterResource(id = R.drawable.fortune_logo),
                        contentDescription = "Fortune Bank Logo",
                        modifier = Modifier
                            .size(84.dp)
                            .clip(RoundedCornerShape(20.dp))
                    )

                    Text(
                        "FORTUNE BANK",
                        fontWeight = FontWeight.Bold,
                        fontSize = 22.sp,
                        color = FortuneGold
                    )

                    Text(
                        "Retail Mobile Banking",
                        style = MaterialTheme.typography.bodySmall,
                        color = Color.Gray
                    )
                }

                OutlinedTextField(
                    value = emailOrPhone,
                    onValueChange = { emailOrPhone = it },
                    label = { Text("Email or Phone") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )

                OutlinedTextField(
                    value = password,
                    onValueChange = { password = it },
                    label = { Text("Password") },
                    singleLine = true,
                    visualTransformation = PasswordVisualTransformation(),
                    modifier = Modifier.fillMaxWidth()
                )

                TextButton(
                    onClick = { showServerField = !showServerField },
                    contentPadding = PaddingValues(0.dp)
                ) {
                    Text(if (showServerField) "Hide Core API URL" else "Configure Core API URL ($baseUrl)", fontSize = 12.sp)
                }

                if (showServerField) {
                    OutlinedTextField(
                        value = baseUrl,
                        onValueChange = { baseUrl = it },
                        label = { Text("Core API Base URL") },
                        supportingText = {
                            Text("Cloud: https://fortune-bank-api.onrender.com")
                        },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                }

                state.errorMessage?.let {
                    Text(it, color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodySmall)
                }

                Button(
                    onClick = { onLogin(baseUrl, emailOrPhone, password) },
                    enabled = !state.isLoading && emailOrPhone.isNotBlank() && password.isNotBlank(),
                    modifier = Modifier
                        .fillMaxWidth()
                        .height(50.dp),
                    shape = RoundedCornerShape(12.dp),
                    colors = ButtonDefaults.buttonColors(containerColor = FortuneGold)
                ) {
                    if (state.isLoading) {
                        CircularProgressIndicator(modifier = Modifier.size(22.dp), color = Color.White, strokeWidth = 2.dp)
                    } else {
                        Text("Sign In Securely", fontWeight = FontWeight.Bold, color = Color.White)
                    }
                }

                TextButton(
                    onClick = onGoRegister,
                    modifier = Modifier.align(Alignment.CenterHorizontally)
                ) {
                    Text("New to Fortune Bank? Open an Account")
                }
            }
        }
    }
}

@Composable
fun RegisterScreen(
    state: RetailUiState,
    onRegister: (String, String, String, String, String, String, String) -> Unit,
    onBackToLogin: () -> Unit
) {
    var baseUrl by remember(state.apiBaseUrl) { mutableStateOf(state.apiBaseUrl) }
    var fullName by remember { mutableStateOf("") }
    var email by remember { mutableStateOf("") }
    var phone by remember { mutableStateOf("+959") }
    var nationalId by remember { mutableStateOf("") }
    var password by remember { mutableStateOf("") }
    var pin by remember { mutableStateOf("") }

    Column(
        modifier = Modifier
            .fillMaxSize()
            .background(MaterialTheme.colorScheme.background)
            .padding(20.dp)
            .verticalScroll(rememberScrollState()),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        Spacer(Modifier.height(16.dp))
        Text("Open Fortune Bank Account", style = MaterialTheme.typography.headlineSmall, fontWeight = FontWeight.Bold)
        Text("New accounts start as PENDING_KYC until approved by a branch compliance officer.", color = Color.Gray, fontSize = 13.sp)

        OutlinedTextField(value = fullName, onValueChange = { fullName = it }, label = { Text("Full Name") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(value = email, onValueChange = { email = it }, label = { Text("Email Address") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(value = phone, onValueChange = { phone = it }, label = { Text("Phone Number") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(value = nationalId, onValueChange = { nationalId = it }, label = { Text("National ID / NRC") }, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(
            value = password,
            onValueChange = { password = it },
            label = { Text("Password (min 8 chars)") },
            visualTransformation = PasswordVisualTransformation(),
            modifier = Modifier.fillMaxWidth()
        )
        OutlinedTextField(
            value = pin,
            onValueChange = { if (it.length <= 6 && it.all(Char::isDigit)) pin = it },
            label = { Text("6-Digit Transaction PIN") },
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword),
            visualTransformation = PasswordVisualTransformation(),
            modifier = Modifier.fillMaxWidth()
        )

        state.errorMessage?.let {
            Text(it, color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodySmall)
        }

        Button(
            onClick = { onRegister(baseUrl, fullName, email, phone, password, pin, nationalId) },
            enabled = !state.isLoading && fullName.isNotBlank() && email.isNotBlank() && password.length >= 8 && pin.length == 6,
            modifier = Modifier.fillMaxWidth().height(50.dp),
            colors = ButtonDefaults.buttonColors(containerColor = FortuneGold)
        ) {
            Text(if (state.isLoading) "Submitting KYC..." else "Create Retail Account", color = Color.White, fontWeight = FontWeight.Bold)
        }

        TextButton(onClick = onBackToLogin, modifier = Modifier.align(Alignment.CenterHorizontally)) {
            Text("Already registered? Back to Sign In")
        }
    }
}