package com.fortunebank.mobile.ui.screens

import androidx.compose.foundation.background
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.filled.CurrencyExchange
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fortunebank.mobile.ui.theme.*
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.net.HttpURLConnection
import java.net.URL
import java.util.Locale

private data class FxRateRow(
    val code: String,
    val name: String,
    val flag: String,
    val midRate: Double
) {
    val buyRate: Double get() = midRate * 0.994
    val sellRate: Double get() = midRate * 1.008
}

private data class LiveFxPayload(
    val isLive: Boolean,
    val updatedLabel: String,
    val rates: List<FxRateRow>
)

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun LiveRatesScreen(onBack: () -> Unit) {
    val scope = rememberCoroutineScope()
    var isLoading by remember { mutableStateOf(true) }
    var fxData by remember { mutableStateOf<LiveFxPayload?>(null) }
    var usdInput by remember { mutableStateOf("100") }
    var selectedCode by remember { mutableStateOf("MMK") }

    fun reloadRates() {
        scope.launch {
            isLoading = true
            fxData = fetchLiveExchangeRates()
            isLoading = false
        }
    }

    LaunchedEffect(Unit) { reloadRates() }

    val rates = fxData?.rates.orEmpty()
    val chosen = rates.firstOrNull { it.code == selectedCode } ?: rates.firstOrNull()
    val parsedUsd = usdInput.toDoubleOrNull() ?: 0.0
    val convertedValue = if (chosen != null) parsedUsd * chosen.midRate else 0.0

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Live Market FX Rates", fontWeight = FontWeight.Bold) },
                navigationIcon = {
                    IconButton(onClick = onBack) { Icon(Icons.AutoMirrored.Filled.ArrowBack, "Back") }
                },
                actions = {
                    IconButton(onClick = { reloadRates() }) {
                        Icon(Icons.Default.Refresh, "Refresh Live Rates")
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
            if (isLoading) {
                item { LinearProgressIndicator(modifier = Modifier.fillMaxWidth()) }
            }

            // Live Status & Instant Converter Card
            item {
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .background(
                            Brush.linearGradient(listOf(FortuneNavy, FortuneNavyCard)),
                            RoundedCornerShape(20.dp)
                        )
                        .padding(18.dp)
                ) {
                    Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                        Row(
                            modifier = Modifier.fillMaxWidth(),
                            horizontalArrangement = Arrangement.SpaceBetween,
                            verticalAlignment = Alignment.CenterVertically
                        ) {
                            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                                Box(
                                    modifier = Modifier
                                        .size(8.dp)
                                        .clip(CircleShape)
                                        .background(if (fxData?.isLive == true) FortuneEmerald else FortuneGold)
                                )
                                Text(
                                    text = if (fxData?.isLive == true) "LIVE MARKET FEED" else "REFERENCE FEED",
                                    color = Color(0xFFFBBF24),
                                    fontWeight = FontWeight.Bold,
                                    fontSize = 11.sp
                                )
                            }
                            Text(
                                text = fxData?.updatedLabel ?: "Syncing...",
                                color = Color(0xFF94A3B8),
                                fontSize = 11.sp
                            )
                        }

                        OutlinedTextField(
                            value = usdInput,
                            onValueChange = { usdInput = it },
                            label = { Text("Amount in USD", color = Color(0xFFCBD5E1)) },
                            prefix = { Text("$ ", color = Color.White, fontWeight = FontWeight.Bold) },
                            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal),
                            singleLine = true,
                            colors = OutlinedTextFieldDefaults.colors(
                                focusedTextColor = Color.White,
                                unfocusedTextColor = Color.White,
                                focusedBorderColor = FortuneGold,
                                unfocusedBorderColor = Color(0xFF475569)
                            ),
                            modifier = Modifier.fillMaxWidth()
                        )

                        Row(
                            modifier = Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
                            horizontalArrangement = Arrangement.spacedBy(8.dp)
                        ) {
                            rates.forEach { row ->
                                FilterChip(
                                    selected = selectedCode == row.code,
                                    onClick = { selectedCode = row.code },
                                    label = { Text("${row.flag} ${row.code}", fontSize = 12.sp) }
                                )
                            }
                        }

                        Surface(
                            color = Color(0xFF0F172A),
                            shape = RoundedCornerShape(14.dp),
                            modifier = Modifier.fillMaxWidth()
                        ) {
                            Row(
                                modifier = Modifier.padding(14.dp),
                                horizontalArrangement = Arrangement.SpaceBetween,
                                verticalAlignment = Alignment.CenterVertically
                            ) {
                                Column {
                                    Text("Estimated Converted Value", color = Color(0xFF94A3B8), fontSize = 11.sp)
                                    Text(
                                        text = if (chosen != null) "${formatFx(convertedValue)} ${chosen.code}" else "—",
                                        color = Color.White,
                                        fontWeight = FontWeight.Bold,
                                        fontSize = 22.sp
                                    )
                                }
                                Icon(Icons.Default.CurrencyExchange, null, tint = FortuneGold, modifier = Modifier.size(28.dp))
                            }
                        }
                    }
                }
            }

            // Board Header
            item {
                Row(
                    modifier = Modifier.fillMaxWidth().padding(horizontal = 6.dp),
                    horizontalArrangement = Arrangement.SpaceBetween
                ) {
                    Text("CURRENCY (1 USD)", fontSize = 11.sp, fontWeight = FontWeight.Bold, color = Color.Gray, modifier = Modifier.weight(1.4f))
                    Text("BANK BUY", fontSize = 11.sp, fontWeight = FontWeight.Bold, color = FortuneEmerald, modifier = Modifier.weight(1f))
                    Text("BANK SELL", fontSize = 11.sp, fontWeight = FontWeight.Bold, color = FortuneGold, modifier = Modifier.weight(1f))
                }
            }

            items(rates) { row ->
                Card(shape = RoundedCornerShape(14.dp), modifier = Modifier.fillMaxWidth()) {
                    Row(
                        modifier = Modifier.fillMaxWidth().padding(14.dp),
                        verticalAlignment = Alignment.CenterVertically
                    ) {
                        Column(modifier = Modifier.weight(1.4f)) {
                            Text("${row.flag} ${row.code}", fontWeight = FontWeight.Bold, fontSize = 15.sp)
                            Text(row.name, fontSize = 11.sp, color = Color.Gray)
                        }
                        Text(
                            text = formatFx(row.buyRate),
                            fontWeight = FontWeight.SemiBold,
                            fontSize = 13.sp,
                            color = FortuneEmerald,
                            modifier = Modifier.weight(1f)
                        )
                        Text(
                            text = formatFx(row.sellRate),
                            fontWeight = FontWeight.SemiBold,
                            fontSize = 13.sp,
                            color = FortuneGold,
                            modifier = Modifier.weight(1f)
                        )
                    }
                }
            }

            item { Spacer(Modifier.height(18.dp)) }
        }
    }
}

private fun formatFx(value: Double): String = when {
    value >= 100.0 -> String.format(Locale.US, "%,.0f", value)
    value >= 10.0 -> String.format(Locale.US, "%,.2f", value)
    else -> String.format(Locale.US, "%,.4f", value)
}

private suspend fun fetchLiveExchangeRates(): LiveFxPayload = withContext(Dispatchers.IO) {
    val catalog = listOf(
        Triple("MMK", "Myanmar Kyat", "MM"),
        Triple("THB", "Thai Baht", "TH"),
        Triple("SGD", "Singapore Dollar", "SG"),
        Triple("EUR", "Euro", "EU"),
        Triple("GBP", "British Pound", "UK"),
        Triple("JPY", "Japanese Yen", "JP"),
        Triple("CNY", "Chinese Yuan", "CN"),
        Triple("MYR", "Malaysian Ringgit", "MY"),
        Triple("KRW", "South Korean Won", "KR")
    )

    val fallbackMap = mapOf(
        "MMK" to 2100.0,
        "THB" to 34.50,
        "SGD" to 1.34,
        "EUR" to 0.92,
        "GBP" to 0.79,
        "JPY" to 153.50,
        "CNY" to 7.24,
        "MYR" to 4.42,
        "KRW" to 1390.0
    )

    runCatching {
        val conn = (URL("https://open.er-api.com/v6/latest/USD").openConnection() as HttpURLConnection).apply {
            requestMethod = "GET"
            connectTimeout = 7000
            readTimeout = 7000
        }
        val body = conn.inputStream.bufferedReader().use { it.readText() }
        conn.disconnect()

        val json = JSONObject(body)
        val ratesJson = json.getJSONObject("rates")
        val updatedRaw = json.optString("time_last_update_utc", "Live")
        val shortTime = updatedRaw.take(16)

        val liveRows = catalog.map { (code, name, tag) ->
            FxRateRow(code, name, tag, ratesJson.optDouble(code, fallbackMap[code] ?: 1.0))
        }
        LiveFxPayload(isLive = true, updatedLabel = shortTime, rates = liveRows)
    }.getOrElse {
        LiveFxPayload(
            isLive = false,
            updatedLabel = "Offline Reference",
            rates = catalog.map { (code, name, tag) ->
                FxRateRow(code, name, tag, fallbackMap[code] ?: 1.0)
            }
        )
    }
}