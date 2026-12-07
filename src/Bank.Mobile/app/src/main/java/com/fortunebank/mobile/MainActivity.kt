package com.fortunebank.mobile

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.lifecycle.viewmodel.compose.viewModel
import androidx.navigation.compose.*
import com.fortunebank.mobile.ui.screens.*
import com.fortunebank.mobile.ui.theme.FortuneBankTheme
import com.fortunebank.mobile.viewmodel.RetailViewModel

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        setContent {
            FortuneBankTheme(darkTheme = true) {
                Surface(
                    modifier = Modifier.fillMaxSize(),
                    color = MaterialTheme.colorScheme.background
                ) {
                    FortuneBankMobileApp()
                }
            }
        }
    }
}

@Composable
fun FortuneBankMobileApp(vm: RetailViewModel = viewModel()) {
    val state by vm.uiState.collectAsState()
    val nav = rememberNavController()

    if (state.isCheckingSession) {
        Box(modifier = Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
            CircularProgressIndicator()
        }
        return
    }

    LaunchedEffect(state.isAuthenticated) {
        val target = if (state.isAuthenticated) "dashboard" else "login"
        if (nav.currentDestination?.route != target) {
            nav.navigate(target) {
                popUpTo(0) { inclusive = true }
            }
        }
    }

    NavHost(
        navController = nav,
        startDestination = if (state.isAuthenticated) "dashboard" else "login"
    ) {
        composable("login") {
            LoginScreen(
                state = state,
                onLogin = { url, user, pwd -> vm.login(url, user, pwd) },
                onGoRegister = {
                    vm.clearMessages()
                    nav.navigate("register")
                }
            )
        }

        composable("register") {
            RegisterScreen(
                state = state,
                onRegister = { url, name, email, phone, pwd, pin, nrc ->
                    vm.register(url, name, email, phone, pwd, pin, nrc)
                },
                onBackToLogin = { nav.popBackStack() }
            )
        }

        composable("dashboard") {
            DashboardScreen(
                state = state,
                onRefresh = { vm.refreshDashboard() },
                onToggleHideBalance = { vm.toggleHideBalance() },
                onOpenTransfer = {
                    vm.resetTransferFlow()
                    nav.navigate("transfer")
                },
                onOpenTransactions = {
                    vm.loadAllTransactions()
                    nav.navigate("transactions")
                },
                onOpenProfile = {
                    vm.clearMessages()
                    nav.navigate("profile")
                },
                onOpenBillPay = {
                    vm.resetTransferFlow()
                    nav.navigate("billpay")
                },
                onOpenReceiveQr = { nav.navigate("receiveqr") },
                onOpenSupport = {
                    vm.clearMessages()
                    nav.navigate("support")
                },
                onOpenRates = { nav.navigate("rates") },
                onOpenGiftCards = {
                    vm.resetTransferFlow()
                    nav.navigate("giftcards")
                },
                onOpenMoreServices = {
                    vm.resetTransferFlow()
                    nav.navigate("more")
                },
                onQrScanned = { rawQr ->
                    vm.resetTransferFlow()
                    vm.onQrScanned(rawQr)
                    nav.navigate("transfer")
                },
                onLogout = { vm.logout() }
            )
        }

        composable("transfer") {
            TransferScreen(
                state = state,
                onBack = { nav.popBackStack() },
                onLookup = { vm.lookupRecipient(it) },
                onQrScanned = { vm.onQrScanned(it) },
                onConfirmTransfer = { acc, amt, desc, pin ->
                    vm.submitP2PTransfer(acc, amt, desc, pin) {
                        nav.navigate("receipt") {
                            popUpTo("dashboard") { inclusive = false }
                        }
                    }
                }
            )
        }

        composable("profile") {
            ProfileEditScreen(
                state = state,
                onBack = { nav.popBackStack() },
                onLoadProfile = { vm.loadProfile() },
                onSubmitProfileChange = { name, phone, addr, nrc, photo, nrcPhoto, reason ->
                    vm.submitProfileEdit(name, phone, addr, nrc, photo, nrcPhoto, reason)
                },
                onChangePin = { oldPin, newPin -> vm.changePin(oldPin, newPin) }
            )
        }

        composable("billpay") {
            MyanmarBillPayScreen(
                state = state,
                onBack = { nav.popBackStack() },
                onPay = { cat, biller, target, amt, pin ->
                    vm.submitBillPayment(cat, biller, target, amt, pin) {
                        nav.navigate("receipt") {
                            popUpTo("dashboard") { inclusive = false }
                        }
                    }
                }
            )
        }

        composable("rates") {
            LiveRatesScreen(onBack = { nav.popBackStack() })
        }

        composable("giftcards") {
            GiftCardsScreen(
                state = state,
                onBack = { nav.popBackStack() },
                onBuyGiftCard = { biller, target, amt, pin ->
                    vm.submitBillPayment("BILL_PAYMENT", biller, target, amt, pin) {
                        nav.navigate("receipt") {
                            popUpTo("dashboard") { inclusive = false }
                        }
                    }
                }
            )
        }

        composable("more") {
            MoreServicesScreen(
                state = state,
                onBack = { nav.popBackStack() },
                onDonate = { cause, amt, pin ->
                    vm.submitBillPayment("BILL_PAYMENT", "CHARITY_MM", cause, amt, pin) {
                        nav.navigate("receipt") {
                            popUpTo("dashboard") { inclusive = false }
                        }
                    }
                }
            )
        }

        composable("receiveqr") {
            ReceiveQrScreen(state = state, onBack = { nav.popBackStack() })
        }

        composable("receipt") {
            ReceiptScreen(
                receipt = state.lastReceipt,
                onDone = { nav.popBackStack("dashboard", inclusive = false) }
            )
        }

        composable("transactions") {
            TransactionsScreen(
                state = state,
                onBack = { nav.popBackStack() },
                onRefresh = { vm.loadAllTransactions() }
            )
        }

        composable("support") {
            SupportChatScreen(
                state = state,
                onBack = { nav.popBackStack() },
                onPollMessages = { silent -> vm.loadSupportMessages(silent) },
                onSendMessage = { text -> vm.sendSupportMessage(text) }
            )
        }
    }
}