
package com.fortunebank.mobile

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material3.CircularProgressIndicator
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
            FortuneBankTheme {
                FortuneBankMobileApp()
            }
        }
    }
}

@Composable
fun FortuneBankMobileApp(vm: RetailViewModel = viewModel()) {
    val state by vm.uiState.collectAsState()
    val nav = rememberNavController()

    if (state.isCheckingSession) {
        Box(
            modifier = Modifier.fillMaxSize(),
            contentAlignment = Alignment.Center
        ) {
            CircularProgressIndicator()
        }
        return
    }

    LaunchedEffect(state.isAuthenticated) {
        if (state.isAuthenticated) {
            nav.navigate("dashboard") {
                popUpTo(0) { inclusive = true }
            }
        } else {
            nav.navigate("login") {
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
                onLogin = { url, user, pwd ->
                    vm.login(url, user, pwd)
                },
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
                onBackToLogin = {
                    nav.popBackStack()
                }
            )
        }

        composable("dashboard") {
            DashboardScreen(
                state = state,
                onRefresh = {
                    vm.refreshDashboard()
                },
                onToggleHideBalance = {
                    vm.toggleHideBalance()
                },
                onOpenTransfer = {
                    vm.resetTransferFlow()
                    nav.navigate("transfer")
                },
                onOpenTransactions = {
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
                onOpenReceiveQr = {
                    nav.navigate("receiveqr")
                },
                onLogout = {
                    vm.logout()
                }
            )
        }

        composable("transfer") {
            TransferScreen(
                state = state,
                onBack = {
                    nav.popBackStack()
                },
                onLookup = {
                    vm.lookupRecipient(it)
                },
                onConfirmTransfer = { acc, amt, desc, pin ->
                    vm.submitP2PTransfer(acc, amt, desc, pin) {
                        nav.navigate("receipt") {
                            popUpTo("dashboard") {
                                inclusive = false
                            }
                        }
                    }
                }
            )
        }

        composable("profile") {
            ProfileEditScreen(
                state = state,
                onBack = {
                    nav.popBackStack()
                },
                onLoadProfile = {
                    vm.loadProfile()
                },
                onSubmitProfileChange = { name, phone, addr, nrc, photo, nrcPhoto, reason ->
                    vm.submitProfileEdit(
                        name,
                        phone,
                        addr,
                        nrc,
                        photo,
                        nrcPhoto,
                        reason
                    )
                },
                onChangePin = { oldPin, newPin ->
                    vm.changePin(oldPin, newPin)
                }
            )
        }

        composable("billpay") {
            MyanmarBillPayScreen(
                state = state,
                onBack = {
                    nav.popBackStack()
                },
                onPay = { cat, biller, target, amt, pin ->
                    vm.submitBillPayment(cat, biller, target, amt, pin) {
                        nav.navigate("receipt") {
                            popUpTo("dashboard") {
                                inclusive = false
                            }
                        }
                    }
                }
            )
        }

        composable("receiveqr") {
            ReceiveQrScreen(
                state = state,
                onBack = {
                    nav.popBackStack()
                }
            )
        }

        composable("receipt") {
            ReceiptScreen(
                receipt = state.lastReceipt,
                onDone = {
                    nav.popBackStack("dashboard", inclusive = false)
                }
            )
        }

        composable("transactions") {
            TransactionsScreen(
                state = state,
                onBack = {
                    nav.popBackStack()
                },
                onRefresh = {
                    vm.loadAllTransactions()
                }
            )
        }
    }
}
