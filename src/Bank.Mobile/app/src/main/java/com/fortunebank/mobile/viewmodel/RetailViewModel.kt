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
    val apiBaseUrl: String = "https://fortune-bank-api.onrender.com/",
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
    val hideBalance: Boolean = false,
    val profile: CustomerProfileDto? = null,
    val scannedAccountNumber: String = "",
    val supportMessages: List<SupportMessageDto> = emptyList(),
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
                infoMessage = null,
                scannedAccountNumber = ""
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

    fun onQrScanned(rawPayload: String) {
        val trimmed = rawPayload.trim()
        val accountNo = if (trimmed.startsWith("FTB|", ignoreCase = true)) {
            trimmed.split("|").getOrNull(1)?.trim().orEmpty()
        } else {
            trimmed
        }

        if (accountNo.isBlank()) {
            _uiState.update { it.copy(errorMessage = "Invalid Fortune Bank QR code.") }
            return
        }

        _uiState.update {
            it.copy(
                scannedAccountNumber = accountNo,
                verifiedRecipient = null,
                errorMessage = null
            )
        }
        lookupRecipient(accountNo)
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
                    val errMsg = apiClient.parseError(res)
                    if (res.code() == 401 && (errMsg.contains("revoked", true) || errMsg.startsWith("Request failed"))) {
                        // Empty-body 401 from ASP.NET JWT middleware = expired token
                        forceLocalSignOut("Session expired. Please sign in again.")
                    } else {
                        // Shows the real JSON error (e.g., "Invalid 6-digit transaction PIN.")
                        _uiState.update { it.copy(isLoading = false, errorMessage = errMsg) }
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

    fun loadProfile() {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoading = true, errorMessage = null) }
            try {
                val res = apiClient.service().getProfile()
                if (res.isSuccessful && res.body() != null) {
                    _uiState.update { it.copy(profile = res.body(), isLoading = false) }
                } else {
                    _uiState.update { it.copy(isLoading = false, errorMessage = apiClient.parseError(res)) }
                }
            } catch (e: Exception) {
                _uiState.update { it.copy(isLoading = false, errorMessage = "Could not load profile: ${e.localizedMessage}") }
            }
        }
    }

    fun submitProfileEdit(
        fullName: String,
        phone: String,
        address: String,
        nationalId: String,
        newPhotoBase64: String?,
        nrcPhotoBase64: String?,
        reason: String
    ) {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoading = true, errorMessage = null, infoMessage = null) }
            try {
                val req = SubmitProfileChangeRequest(
                    fullName = fullName.trim(),
                    phone = phone.trim(),
                    address = address.trim(),
                    nationalIdNumber = nationalId.trim(),
                    newPhotoBase64 = newPhotoBase64,
                    nrcPhotoBase64 = nrcPhotoBase64,
                    reason = reason.ifBlank { "Customer profile update" }
                )
                val res = apiClient.service().submitProfileChange(req)
                if (res.isSuccessful) {
                    fetchDashboardInternal(silent = true)
                    loadProfile()
                    _uiState.update {
                        it.copy(
                            isLoading = false,
                            infoMessage = "Submitted! Visit/wait for Fortune Bank compliance approval to re-activate your account."
                        )
                    }
                } else {
                    _uiState.update { it.copy(isLoading = false, errorMessage = apiClient.parseError(res)) }
                }
            } catch (e: Exception) {
                _uiState.update { it.copy(isLoading = false, errorMessage = "Upload failed: ${e.localizedMessage}") }
            }
        }
    }

    fun changePin(currentPin: String, newPin: String) {
        viewModelScope.launch {
            _uiState.update { it.copy(isLoading = true, errorMessage = null, infoMessage = null) }
            try {
                val res = apiClient.service().changePin(ChangePinRequest(currentPin, newPin))
                if (res.isSuccessful) {
                    _uiState.update { it.copy(isLoading = false, infoMessage = "6-digit transaction PIN updated.") }
                } else {
                    _uiState.update { it.copy(isLoading = false, errorMessage = apiClient.parseError(res)) }
                }
            } catch (e: Exception) {
                _uiState.update { it.copy(isLoading = false, errorMessage = "PIN change error: ${e.localizedMessage}") }
            }
        }
    }

    fun submitBillPayment(
        category: String,
        billerCode: String,
        referenceTarget: String,
        amountText: String,
        pin: String,
        onSuccess: () -> Unit
    ) {
        val amount = runCatching { BigDecimal(amountText.trim()) }.getOrNull()
        if (amount == null || amount <= BigDecimal.ZERO) {
            _uiState.update { it.copy(errorMessage = "Enter a valid positive amount.") }
            return
        }
        val idemKey = _uiState.value.pendingIdempotencyKey ?: UUID.randomUUID().toString()
        _uiState.update { it.copy(pendingIdempotencyKey = idemKey, isLoading = true, errorMessage = null) }

        viewModelScope.launch {
            try {
                val res = apiClient.service().payMyanmarBill(
                    idemKey,
                    BillPaymentRequest(category, billerCode, referenceTarget.trim(), amount, pin)
                )
                if (res.isSuccessful && res.body() != null) {
                    fetchDashboardInternal(silent = true)
                    _uiState.update { it.copy(lastReceipt = res.body(), pendingIdempotencyKey = null, isLoading = false) }
                    onSuccess()
                } else {
                    _uiState.update { it.copy(isLoading = false, errorMessage = apiClient.parseError(res)) }
                }
            } catch (e: Exception) {
                _uiState.update { it.copy(isLoading = false, errorMessage = "Network error. Safe to retry (Idempotency protected).") }
            }
        }
    }
    fun loadSupportMessages(silent: Boolean = false) {
        viewModelScope.launch {
            if (!silent) _uiState.update { it.copy(isLoading = true, errorMessage = null) }
            try {
                val res = apiClient.service().getSupportMessages()
                if (res.isSuccessful && res.body() != null) {
                    _uiState.update { it.copy(supportMessages = res.body()!!, isLoading = false) }
                } else if (!silent) {
                    _uiState.update { it.copy(isLoading = false, errorMessage = apiClient.parseError(res)) }
                }
            } catch (e: Exception) {
                if (!silent) _uiState.update { it.copy(isLoading = false, errorMessage = "Chat sync error: ${e.localizedMessage}") }
            }
        }
    }

    fun sendSupportMessage(text: String) {
        val clean = text.trim()
        if (clean.isEmpty()) return
        viewModelScope.launch {
            try {
                val res = apiClient.service().sendSupportMessage(SendSupportMessageRequest(clean))
                if (res.isSuccessful && res.body() != null) {
                    _uiState.update { it.copy(supportMessages = it.supportMessages + res.body()!!, errorMessage = null) }
                } else {
                    _uiState.update { it.copy(errorMessage = apiClient.parseError(res)) }
                }
            } catch (e: Exception) {
                _uiState.update { it.copy(errorMessage = "Could not send message: ${e.localizedMessage}") }
            }
        }
    }
}