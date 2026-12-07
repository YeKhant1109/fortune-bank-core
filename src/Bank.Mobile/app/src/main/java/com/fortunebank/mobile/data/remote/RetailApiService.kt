package com.fortunebank.mobile.data.remote

import com.fortunebank.mobile.data.model.*
import retrofit2.Response
import retrofit2.http.*

interface RetailApiService {

    @POST("api/v1/retail/auth/register")
    suspend fun register(@Body body: CustomerRegisterRequest): Response<AuthTokenResponse>

    @POST("api/v1/retail/auth/login")
    suspend fun login(@Body body: CustomerLoginRequest): Response<AuthTokenResponse>

    @POST("api/v1/retail/auth/logout")
    suspend fun logout(): Response<Unit>

    @GET("api/v1/retail/dashboard")
    suspend fun getDashboard(): Response<RetailDashboardResponse>

    @GET("api/v1/retail/lookup/{accountNumber}")
    suspend fun lookupRecipient(@Path("accountNumber") accountNumber: String): Response<RecipientLookupResponse>

    @POST("api/v1/retail/transfers")
    suspend fun executeTransfer(
        @Header("Idempotency-Key") idempotencyKey: String,
        @Body body: P2PTransferRequest
    ): Response<TransferReceiptResponse>

    @GET("api/v1/retail/transactions")
    suspend fun getTransactions(): Response<List<TransactionItemDto>>

    @GET("api/v1/retail/profile")
    suspend fun getProfile(): Response<CustomerProfileDto>

    @POST("api/v1/retail/profile/change-request")
    suspend fun submitProfileChange(
        @Body body: SubmitProfileChangeRequest
    ): Response<Unit>

    @POST("api/v1/retail/profile/pin")
    suspend fun changePin(
        @Body body: ChangePinRequest
    ): Response<Unit>

    @POST("api/v1/retail/bill-pay")
    suspend fun payMyanmarBill(
        @Header("Idempotency-Key") idempotencyKey: String,
        @Body body: BillPaymentRequest
    ): Response<TransferReceiptResponse>

    @GET("api/v1/retail/support/messages")
    suspend fun getSupportMessages(): Response<List<SupportMessageDto>>

    @POST("api/v1/retail/support/messages")
    suspend fun sendSupportMessage(@Body body: SendSupportMessageRequest): Response<SupportMessageDto>
}