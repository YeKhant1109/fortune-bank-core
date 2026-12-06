package com.fortunebank.mobile.ui.screens

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.net.Uri
import android.util.Base64
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts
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
import androidx.compose.material.icons.filled.CameraAlt
import androidx.compose.material.icons.filled.Lock
import androidx.compose.material.icons.filled.Person
import androidx.compose.material.icons.filled.UploadFile
import androidx.compose.material.icons.filled.VerifiedUser
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fortunebank.mobile.ui.theme.*
import com.fortunebank.mobile.viewmodel.RetailUiState
import java.io.ByteArrayOutputStream

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun ProfileEditScreen(
    state: RetailUiState,
    onBack: () -> Unit,
    onLoadProfile: () -> Unit,
    onSubmitProfileChange: (String, String, String, String, String?, String?, String) -> Unit,
    onChangePin: (String, String) -> Unit
) {
    val context = LocalContext.current
    LaunchedEffect(Unit) { onLoadProfile() }

    val p = state.profile
    var fullName by remember(p) { mutableStateOf(p?.fullName.orEmpty()) }
    var phone by remember(p) { mutableStateOf(p?.phone.orEmpty()) }
    var address by remember(p) { mutableStateOf(p?.address.orEmpty()) }
    var nationalId by remember(p) { mutableStateOf(p?.nationalIdNumber.orEmpty()) }
    var reason by remember { mutableStateOf("Updating profile photo / contact details") }

    var newPhotoBase64 by remember { mutableStateOf<String?>(null) }
    var nrcPhotoBase64 by remember { mutableStateOf<String?>(null) }

    var currentPin by remember { mutableStateOf("") }
    var newPin by remember { mutableStateOf("") }

    val avatarPicker = rememberLauncherForActivityResult(ActivityResultContracts.PickVisualMedia()) { uri ->
        if (uri != null) newPhotoBase64 = compressUriToBase64(context, uri)
    }
    val nrcPicker = rememberLauncherForActivityResult(ActivityResultContracts.PickVisualMedia()) { uri ->
        if (uri != null) nrcPhotoBase64 = compressUriToBase64(context, uri)
    }

    val previewAvatar = remember(newPhotoBase64, p?.profilePhotoBase64) {
        decodeBase64Image(newPhotoBase64 ?: p?.profilePhotoBase64)
    }
    val previewNrc = remember(nrcPhotoBase64) { decodeBase64Image(nrcPhotoBase64) }

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Profile & KYC", fontWeight = FontWeight.Bold, color = Color.White) },
                navigationIcon = {
                    IconButton(onClick = onBack) {
                        Icon(Icons.AutoMirrored.Filled.ArrowBack, "Back", tint = Color.White)
                    }
                },
                colors = TopAppBarDefaults.topAppBarColors(containerColor = FortuneNavy)
            )
        }
    ) { padding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(padding)
                .verticalScroll(rememberScrollState()),
            verticalArrangement = Arrangement.spacedBy(16.dp)
        ) {
            // Premium Navy Identity Header
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .background(Brush.verticalGradient(listOf(FortuneNavy, FortuneNavyCard)))
                    .padding(horizontal = 20.dp, vertical = 20.dp)
            ) {
                Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                    Box(modifier = Modifier.size(84.dp).clickable {
                        avatarPicker.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly))
                    }) {
                        Box(
                            modifier = Modifier
                                .size(82.dp)
                                .clip(CircleShape)
                                .background(Color(0xFF1E293B)),
                            contentAlignment = Alignment.Center
                        ) {
                            if (previewAvatar != null) {
                                Image(previewAvatar, "Profile Photo", contentScale = ContentScale.Crop, modifier = Modifier.fillMaxSize())
                            } else {
                                Icon(Icons.Default.Person, null, tint = Color.White, modifier = Modifier.size(44.dp))
                            }
                        }
                        Box(
                            modifier = Modifier
                                .size(28.dp)
                                .align(Alignment.BottomEnd)
                                .clip(CircleShape)
                                .background(FortuneGold),
                            contentAlignment = Alignment.Center
                        ) {
                            Icon(Icons.Default.CameraAlt, "Change Photo", tint = Color.White, modifier = Modifier.size(16.dp))
                        }
                    }

                    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        Text(p?.fullName ?: "Loading...", color = Color.White, fontWeight = FontWeight.Bold, fontSize = 18.sp)
                        Text("Account # ${p?.accountNumber ?: "—"}", color = Color(0xFFFBBF24), fontWeight = FontWeight.SemiBold, fontSize = 13.sp)
                        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                            val statusColor = when (p?.accountStatus) {
                                "ACTIVE" -> FortuneEmerald
                                "FROZEN" -> FortuneRed
                                else -> FortuneGold
                            }
                            Surface(color = statusColor, shape = RoundedCornerShape(8.dp)) {
                                Text(
                                    p?.accountStatus ?: "LOADING",
                                    color = Color.White,
                                    fontSize = 10.sp,
                                    fontWeight = FontWeight.Bold,
                                    modifier = Modifier.padding(horizontal = 8.dp, vertical = 2.dp)
                                )
                            }
                            Text("Daily Cap: $${p?.dailyTransferLimit ?: "5,000.00"}", color = Color(0xFFCBD5E1), fontSize = 11.sp)
                        }
                    }
                }
            }

            Column(
                modifier = Modifier.padding(horizontal = 16.dp),
                verticalArrangement = Arrangement.spacedBy(14.dp)
            ) {
                if (state.isLoading) {
                    LinearProgressIndicator(modifier = Modifier.fillMaxWidth())
                }

                // Compliance Notice Banner
                Card(
                    colors = CardDefaults.cardColors(containerColor = Color(0xFFFEF3C7)),
                    shape = RoundedCornerShape(14.dp)
                ) {
                    Row(modifier = Modifier.padding(12.dp), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        Icon(Icons.Default.VerifiedUser, null, tint = Color(0xFFB45309))
                        Text(
                            text = if (p?.hasPendingProfileChange == true)
                                "Profile re-verification is PENDING branch review. Transfers will resume automatically once approved."
                            else
                                "Editing personal details or photos sends a Maker-Checker request to Fortune Bank. Outgoing transfers pause until a Compliance Officer verifies it.",
                            color = Color(0xFF92400E),
                            fontSize = 12.sp
                        )
                    }
                }

                state.errorMessage?.let {
                    Card(colors = CardDefaults.cardColors(containerColor = Color(0xFFFEE2E2)), shape = RoundedCornerShape(12.dp)) {
                        Text(it, color = FortuneRed, fontSize = 13.sp, modifier = Modifier.padding(12.dp))
                    }
                }
                state.infoMessage?.let {
                    Card(colors = CardDefaults.cardColors(containerColor = Color(0xFFDCFCE7)), shape = RoundedCornerShape(12.dp)) {
                        Text(it, color = FortuneEmerald, fontWeight = FontWeight.SemiBold, fontSize = 13.sp, modifier = Modifier.padding(12.dp))
                    }
                }

                // Card 1: Personal Info & KYC Documents
                Card(shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
                    Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                        Text("Identity & Contact Details", fontWeight = FontWeight.Bold, fontSize = 15.sp)

                        OutlinedTextField(value = fullName, onValueChange = { fullName = it }, label = { Text("Full Name") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                        OutlinedTextField(value = phone, onValueChange = { phone = it }, label = { Text("Phone Number") }, placeholder = { Text("+959...") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                        OutlinedTextField(value = address, onValueChange = { address = it }, label = { Text("Residential Address") }, modifier = Modifier.fillMaxWidth())
                        OutlinedTextField(value = nationalId, onValueChange = { nationalId = it }, label = { Text("National ID / NRC Number") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                        OutlinedTextField(value = reason, onValueChange = { reason = it }, label = { Text("Reason for Change") }, singleLine = true, modifier = Modifier.fillMaxWidth())

                        // NRC Photo Upload Box
                        OutlinedCard(
                            shape = RoundedCornerShape(12.dp),
                            border = BorderStroke(1.dp, if (nrcPhotoBase64 != null) FortuneEmerald else MaterialTheme.colorScheme.outlineVariant),
                            modifier = Modifier.fillMaxWidth().clickable {
                                nrcPicker.launch(PickVisualMediaRequest(ActivityResultContracts.PickVisualMedia.ImageOnly))
                            }
                        ) {
                            Row(
                                modifier = Modifier.padding(12.dp),
                                verticalAlignment = Alignment.CenterVertically,
                                horizontalArrangement = Arrangement.spacedBy(12.dp)
                            ) {
                                if (previewNrc != null) {
                                    Image(
                                        previewNrc,
                                        "NRC Preview",
                                        contentScale = ContentScale.Crop,
                                        modifier = Modifier.size(52.dp).clip(RoundedCornerShape(8.dp))
                                    )
                                } else {
                                    Box(
                                        modifier = Modifier.size(44.dp).clip(RoundedCornerShape(10.dp)).background(FortuneNavy.copy(alpha = 0.08f)),
                                        contentAlignment = Alignment.Center
                                    ) {
                                        Icon(Icons.Default.UploadFile, null, tint = FortuneNavy)
                                    }
                                }
                                Column {
                                    Text(
                                        if (nrcPhotoBase64 != null) "NRC / Identity Photo Attached" else "Upload NRC / Identity Photo",
                                        fontWeight = FontWeight.SemiBold,
                                        fontSize = 13.sp,
                                        color = if (nrcPhotoBase64 != null) FortuneEmerald else MaterialTheme.colorScheme.onSurface
                                    )
                                    Text("Tap to choose from gallery (auto-compressed)", fontSize = 11.sp, color = Color.Gray)
                                }
                            }
                        }

                        Button(
                            onClick = { onSubmitProfileChange(fullName, phone, address, nationalId, newPhotoBase64, nrcPhotoBase64, reason) },
                            enabled = !state.isLoading && p?.hasPendingProfileChange != true && fullName.isNotBlank() && phone.isNotBlank(),
                            modifier = Modifier.fillMaxWidth().height(52.dp),
                            shape = RoundedCornerShape(12.dp),
                            colors = ButtonDefaults.buttonColors(containerColor = FortuneGold)
                        ) {
                            Text("Submit for Bank Re-Verification", color = Color.White, fontWeight = FontWeight.Bold)
                        }
                    }
                }

                // Card 2: 6-Digit PIN Security
                Card(shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
                    Column(modifier = Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                            Icon(Icons.Default.Lock, null, tint = FortuneNavy, modifier = Modifier.size(18.dp))
                            Text("Change 6-Digit Transaction PIN", fontWeight = FontWeight.Bold, fontSize = 15.sp)
                        }
                        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                            OutlinedTextField(
                                value = currentPin,
                                onValueChange = { if (it.length <= 6 && it.all(Char::isDigit)) currentPin = it },
                                label = { Text("Current PIN") },
                                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword),
                                visualTransformation = PasswordVisualTransformation(),
                                singleLine = true,
                                modifier = Modifier.weight(1f)
                            )
                            OutlinedTextField(
                                value = newPin,
                                onValueChange = { if (it.length <= 6 && it.all(Char::isDigit)) newPin = it },
                                label = { Text("New PIN") },
                                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.NumberPassword),
                                visualTransformation = PasswordVisualTransformation(),
                                singleLine = true,
                                modifier = Modifier.weight(1f)
                            )
                        }
                        OutlinedButton(
                            onClick = {
                                onChangePin(currentPin, newPin)
                                currentPin = ""
                                newPin = ""
                            },
                            enabled = !state.isLoading && currentPin.length == 6 && newPin.length == 6,
                            shape = RoundedCornerShape(12.dp),
                            modifier = Modifier.fillMaxWidth().height(46.dp)
                        ) {
                            Text("Update Transaction PIN", fontWeight = FontWeight.SemiBold)
                        }
                    }
                }

                Spacer(Modifier.height(16.dp))
            }
        }
    }
}

private fun compressUriToBase64(context: Context, uri: Uri): String? = runCatching {
    val stream = context.contentResolver.openInputStream(uri) ?: return null
    val original = BitmapFactory.decodeStream(stream)
    stream.close()
    val maxDim = 480f
    val scale = minOf(maxDim / original.width, maxDim / original.height, 1f)
    val resized = Bitmap.createScaledBitmap(
        original,
        (original.width * scale).toInt().coerceAtLeast(1),
        (original.height * scale).toInt().coerceAtLeast(1),
        true
    )
    val out = ByteArrayOutputStream()
    resized.compress(Bitmap.CompressFormat.JPEG, 75, out)
    Base64.encodeToString(out.toByteArray(), Base64.NO_WRAP)
}.getOrNull()

private fun decodeBase64Image(base64: String?): ImageBitmap? {
    if (base64.isNullOrBlank()) return null
    return runCatching {
        val bytes = Base64.decode(base64, Base64.NO_WRAP)
        BitmapFactory.decodeByteArray(bytes, 0, bytes.size)?.asImageBitmap()
    }.getOrNull()
}