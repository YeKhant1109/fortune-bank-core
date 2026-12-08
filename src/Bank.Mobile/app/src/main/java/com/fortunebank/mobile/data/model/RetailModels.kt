package com.fortunebank.mobile.data.model

import java.math.BigDecimal

data class CustomerRegisterRequest(
    val email: String,
    val phone: String,
    val fullName: String,
    val password: String,
    val pin: String,
    val nationalIdNumber: String,
    val documentRef: String
)

data class CustomerLoginRequest(
    val emailOrPhone: String,
    val password: String
)

data class AuthTokenResponse(
    val accessToken: String,
    val expiresAtUtc: String,
    val actorId: String,
    val fullName: String,
    val role: String,
    val channel: String,
    val accountNumber: String? = null
)

data class TransactionItemDto(
    val journalId: String,
    val referenceCode: String,
    val txType: String,
    val entryType: String,
    val amount: BigDecimal,
    val description: String,
    val createdAtUtc: String
)

data class AccountTierDto(
    val level: Int = 0,
    val levelName: String = "Pending KYC • Locked",
    val canTransact: Boolean = false,
    val isUnlimited: Boolean = false,
    val singleTransferLimit: Double = 0.0,
    val dailyTransferLimit: Double = 0.0,
    val dailyUsed: Double = 0.0,
    val remainingDailyLimit: Double = 0.0,
    val unlockedFeatures: List<String> = emptyList(),
    val nextLevelFeatures: List<String> = emptyList()
)

data class RetailDashboardResponse(
    val accountId: String,
    val accountNumber: String,
    val fullName: String,
    val accountStatus: String,
    val kycStatus: String,
    val balance: BigDecimal,
    val recentTransactions: List<TransactionItemDto>,
    val tier: AccountTierDto? = null
)

data class RecipientLookupResponse(
    val accountNumber: String,
    val maskedFullName: String,
    val isActive: Boolean
)

data class P2PTransferRequest(
    val toAccountNumber: String,
    val amount: BigDecimal,
    val pin: String,
    val description: String
)

data class TransferReceiptResponse(
    val journalId: String,
    val referenceCode: String,
    val bankName: String,
    val txType: String,
    val fromAccountNumber: String,
    val toAccountNumber: String,
    val amount: BigDecimal,
    val senderNewBalance: BigDecimal,
    val description: String,
    val createdAtUtc: String
)

data class ApiErrorResponse(
    val error: String? = null,
    val title: String? = null
)

data class CustomerProfileDto(
    val customerId: String,
    val accountNumber: String,
    val fullName: String,
    val email: String,
    val phone: String,
    val address: String,
    val nationalIdNumber: String,
    val accountStatus: String,
    val kycStatus: String,
    val dailyTransferLimit: BigDecimal,
    val profilePhotoBase64: String? = null,
    val hasPendingProfileChange: Boolean = false
)

data class SubmitProfileChangeRequest(
    val fullName: String,
    val phone: String,
    val address: String,
    val nationalIdNumber: String,
    val newPhotoBase64: String? = null,
    val nrcPhotoBase64: String? = null,
    val reason: String
)

data class BillPaymentRequest(
    val category: String,
    val billerCode: String,
    val referenceTarget: String,
    val amount: BigDecimal,
    val pin: String
)

data class ChangePinRequest(
    val currentPin: String,
    val newPin: String
)

data class SupportMessageDto(
    val id: String,
    val customerId: String,
    val senderType: String,
    val senderName: String,
    val messageText: String,
    val createdAtUtc: String
)

data class SendSupportMessageRequest(
    val messageText: String
)