package com.fortunebank.mobile.ui.screens

import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.fortunebank.mobile.viewmodel.RetailUiState


@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun TransactionsScreen(
    state: RetailUiState,
    onBack: () -> Unit,
    onRefresh: () -> Unit
) {
    var filter by remember { mutableStateOf("ALL") }

    LaunchedEffect(Unit) { onRefresh() }

    val filtered = remember(state.transactions, filter) {
        when (filter) {
            "IN" -> state.transactions.filter { it.entryType.equals("CREDIT", true) }
            "OUT" -> state.transactions.filter { it.entryType.equals("DEBIT", true) }
            else -> state.transactions
        }
    }

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Account Statement", fontWeight = FontWeight.Bold) },
                navigationIcon = { IconButton(onClick = onBack) { Icon(Icons.AutoMirrored.Filled.ArrowBack, "Back") } }
            )
        }
    ) { padding ->
        Column(
            modifier = Modifier.fillMaxSize().padding(padding).padding(horizontal = 16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp)
        ) {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                FilterChip(selected = filter == "ALL", onClick = { filter = "ALL" }, label = { Text("All") })
                FilterChip(selected = filter == "IN", onClick = { filter = "IN" }, label = { Text("Received (+)") })
                FilterChip(selected = filter == "OUT", onClick = { filter = "OUT" }, label = { Text("Sent (-)") })
            }

            if (state.isLoading) {
                LinearProgressIndicator(modifier = Modifier.fillMaxWidth())
            }

            LazyColumn(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                items(filtered) { tx -> TransactionRowCard(tx) }
                item { Spacer(Modifier.height(16.dp)) }
            }
        }
    }
}