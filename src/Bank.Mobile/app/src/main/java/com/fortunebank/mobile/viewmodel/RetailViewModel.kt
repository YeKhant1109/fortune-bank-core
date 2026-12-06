package com.fortunebank.mobile.viewmodel

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.fortunebank.mobile.data.model.*
import com.fortunebank.mobile.data.remote.RetailApiClient
import com.fortunebank.mobile.data.security.SecureSessionStore
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.math.BigDecimal
import java.util.UUID

data class RetailUiState(
    val apiBaseUrl: String = "http://10.0.2.2:5273",
    val isAuthenticated: Boolean = false,
    val isCheckingSession: Boolean = true,
    val isLoading: Boolean = false,
    val errorMessage: String? = null,
    val infoMessage: String? = null,
    val dashboard: RetailDashboardResponse? = null,
    val transactions: List<TransactionItemDto> = emptyList(),
    val verifiedRecipient: RecipientLookupResponse? = null,
    val pendingIdempotencyKey: String? = null,
    val lastReceipt: TransferReceiptResponse? = null,
    val hideBalance: Boolean = false
)

class RetailViewModel(application: Application) : AndroidViewModel(application) {

    private val sessionStore = SecureSessionStore(application)
    private val apiClient = RetailApiClient()

    private val _uiState = MutableStateFlow(RetailUiState())
    val uiState: StateFlow<RetailUiState> = _uiState.asStateFlow()

    init {
        restoreSavedSession()
    }

    private fun restoreSavedSession() {
        viewModelScope.launch {
            val savedUrl = sessionStore.loadBaseUrl()
            apiClient.updateBaseUrl(savedUrl)
            val savedToken = sessionStore.loadToken()

            if (savedToken != null) {
                apiClient.bearerToken = savedToken
                val ok = fetchDashboardInternal(silent = true)
                if (ok) {
                    _uiState.update {
                        it.copy(apiBaseUrl = savedUrl, isAuthenticated = true, isCheckingSession = false)
                    }
                    return@launch
                } else {
                    sessionStore.clearToken()
                    apiClient.bearerToken = null
                }
            }
            _uiState.update { it.copy(apiBaseUrl = savedUrl, isAuthenticated = false, isCheckingSession = false) }
        }
    }

    fun clearMessages() {
        _uiState.update { it.copy(errorMessage = null, infoMessage = null) }
    }

    fun toggleHideBalance() {
        _uiState.update { it.copy(hideBalance = !it.hideBalance) }
    }

    fun login(baseUrl: String, emailOrPhone: String, password: String) {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoading = true, errorMessage = null, infoMessage = null) }
            try {
                apiClient.updateBaseUrl(baseUrl)
                sessionStore.saveBaseUrl(baseUrl)

                val res = apiClient.service().login(CustomerLoginRequest(emailOrPhone.trim(), password))
                if (res.isSuccessful && res.body() != null) {
                    val token = res.body()!!.accessToken
                    apiClient.bearerToken = token
                    sessionStore.saveToken(token)

                    fetchDashboardInternal(silent = false)
                    _uiState.update { it.copy(apiBaseUrl = apiClient.baseUrl, isAuthenticated = true, isLoading = false) }
                } else {
                    _uiState.update { it.copy(isLoading = false, errorMessage = apiClient.parseError(res)) }
                }
            } catch (e: Exception) {
                _uiState.update { it.copy(isLoading = false, errorMessage = "Cannot reach Fortune Bank API: ${e.localizedMessage}") }
            }
        }
    }

    fun register(
        baseUrl: String,
        fullName: String,
        email: String,
        phone: String,
        password: String,
        pin: String,
        nationalId: String
    ) {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoading = true, errorMessage = null, infoMessage = null) }
            try {
                apiClient.updateBaseUrl(baseUrl)
                sessionStore.saveBaseUrl(baseUrl)

                val req = CustomerRegisterRequest(
                    email = email.trim(),
                    phone = phone.trim(),
                    fullName = fullName.trim(),
                    password = password,
                    pin = pin.trim(),
                    nationalIdNumber = nationalId.trim(),
                    documentRef = "mobile_upload/kyc_${System.currentTimeMillis()}.jpg"
                )
                val res = apiClient.service().register(req)
                if (res.isSuccessful && res.body() != null) {
                    val token = res.body()!!.accessToken
                    apiClient.bearerToken = token
                    sessionStore.saveToken(token)

                    fetchDashboardInternal(silent = false)
                    _uiState.update {
                        it.copy(
                            apiBaseUrl = apiClient.baseUrl,
                            isAuthenticated = true,
                            isLoading = false,
                            infoMessage = "Account created (${res.body()!!.accountNumber}). Pending branch KYC approval."
                        )
                    }
                } else {
                    _uiState.update { it.copy(isLoading = false, errorMessage = apiClient.parseError(res)) }
                }
            } catch (e: Exception) {
                _uiState.update { it.copy(isLoading = false, errorMessage = "Registration failed: ${e.localizedMessage}") }
            }
        }
    }

    fun refreshDashboard() {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoading = true, errorMessage = null) }
            fetchDashboardInternal(silent = false)
            _uiState.update { it.copy(isLoading = false) }
        }
    }

    private suspend fun fetchDashboardInternal(silent: Boolean): Boolean {
        return try {
            val res = apiClient.service().getDashboard()
            if (res.isSuccessful && res.body() != null) {
                _uiState.update { it.copy(dashboard = res.body()) }
                true
            } else {
                if (res.code() == 401) {
                    forceLocalSignOut("Session expired or revoked. Please sign in again.")
                } else if (!silent) {
                    _uiState.update { it.copy(errorMessage = apiClient.parseError(res)) }
                }
                false
            }
        } catch (e: Exception) {
            if (!silent) _uiState.update { it.copy(errorMessage = "Network error: ${e.localizedMessage}") }
            false
        }
    }

    fun loadAllTransactions() {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoading = true, errorMessage = null) }
            try {
                val res = apiClient.service().getTransactions()
                if (res.isSuccessful && res.body() != null) {
                    _uiState.update { it.copy(transactions = res.body()!!, isLoading = false) }
                } else {
                    _uiState.update { it.copy(isLoading = false, errorMessage = apiClient.parseError(res)) }
                }
            } catch (e: Exception) {
                _uiState.update { it.copy(isLoading = false, errorMessage = "Could not load statement: ${e.localizedMessage}") }
            }
        }
    }

    fun resetTransferFlow() {
        _uiState.update {
            it.copy(
                verifiedRecipient = null,
                pendingIdempotencyKey = UUID.randomUUID().toString(),
                errorMessage = null,
                infoMessage = null
            )
        }
    }

    fun lookupRecipient(accountNumber: String) {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoading = true, errorMessage = null, verifiedRecipient = null) }
            try {
                val res = apiClient.service().lookupRecipient(accountNumber.trim())
                if (res.isSuccessful && res.body() != null) {
                    val found = res.body()!!
                    _uiState.update {
                        it.copy(
                            verifiedRecipient = found,
                            pendingIdempotencyKey = it.pendingIdempotencyKey ?: UUID.randomUUID().toString(),
                            isLoading = false,
                            errorMessage = if (!found.isActive) "Recipient account is not active." else null
                        )
                    }
                } else {
                    _uiState.update { it.copy(isLoading = false, errorMessage = apiClient.parseError(res)) }
                }
            } catch (e: Exception) {
                _uiState.update { it.copy(isLoading = false, errorMessage = "Lookup error: ${e.localizedMessage}") }
            }
        }
    }

    fun submitP2PTransfer(
        toAccountNumber: String,
        amountText: String,
        description: String,
        pin: String,
        onSuccess: () -> Unit
    ) {
        val amount = runCatching { BigDecimal(amountText.trim()) }.getOrNull()
        if (amount == null || amount <= BigDecimal.ZERO) {
            _uiState.update { it.copy(errorMessage = "Enter a valid positive transfer amount.") }
            return
        }
        if (pin.length != 6 || !pin.all { it.isDigit() }) {
            _uiState.update { it.copy(errorMessage = "Enter your exact 6-digit transaction PIN.") }
            return
        }

        // Preserve one UUID across network retries; generate a fresh one only after a terminal success/reset
        val idemKey = _uiState.value.pendingIdempotencyKey ?: UUID.randomUUID().toString()
        _uiState.update { it.copy(pendingIdempotencyKey = idemKey, isLoading = true, errorMessage = null) }

        viewModelScope.launch {
            try {
                val req = P2PTransferRequest(
                    toAccountNumber = toAccountNumber.trim(),
                    amount = amount,
                    pin = pin,
                    description = description.ifBlank { "Mobile P2P Transfer" }.trim()
                )
                val res = apiClient.service().executeTransfer(idemKey, req)
                if (res.isSuccessful && res.body() != null) {
                    val receipt = res.body()!!
                    fetchDashboardInternal(silent = true)
                    _uiState.update {
                        it.copy(
                            lastReceipt = receipt,
                            pendingIdempotencyKey = null,
                            verifiedRecipient = null,
                            isLoading = false
                        )
                    }
                    onSuccess()
                } else {
                    if (res.code() == 401 && apiClient.parseError(res).contains("revoked", true)) {
                        forceLocalSignOut("Session revoked. Please sign in again.")
                    } else {
                        _uiState.update { it.copy(isLoading = false, errorMessage = apiClient.parseError(res)) }
                    }
                }
            } catch (e: Exception) {
                // Keep the SAME pendingIdempotencyKey so tapping Confirm again is 100% safe!
                _uiState.update {
                    it.copy(
                        isLoading = false,
                        errorMessage = "Network timeout. Tap Confirm again safely (protected by Idempotency-Key)."
                    )
                }
            }
        }
    }

    fun logout() {
        viewModelScope.launch {
            runCatching { apiClient.service().logout() }
            forceLocalSignOut(null)
        }
    }

    private suspend fun forceLocalSignOut(reason: String?) {
        sessionStore.clearToken()
        apiClient.bearerToken = null
        _uiState.update {
            RetailUiState(
                apiBaseUrl = it.apiBaseUrl,
                isAuthenticated = false,
                isCheckingSession = false,
                errorMessage = reason
            )
        }
    }
}