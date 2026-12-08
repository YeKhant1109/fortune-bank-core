package com.fortunebank.mobile.data.remote

import com.fortunebank.mobile.data.model.ApiErrorResponse
import com.google.gson.Gson
import okhttp3.OkHttpClient
import okhttp3.logging.HttpLoggingInterceptor
import retrofit2.Response
import retrofit2.Retrofit
import retrofit2.converter.gson.GsonConverterFactory
import java.util.concurrent.TimeUnit

class RetailApiClient {

    @Volatile
    var bearerToken: String? = null

    @Volatile
    var baseUrl: String = "https://fortune-bank-api.onrender.com/"
        private set

    private val gson = Gson()
    private var cachedApi: RetailApiService? = null

    fun updateBaseUrl(newUrl: String) {
        val cleaned = newUrl.trim().trimEnd('/')
        if (cleaned.isNotEmpty() && cleaned != baseUrl) {
            baseUrl = cleaned
            cachedApi = null
        }
    }

    fun service(): RetailApiService {
        cachedApi?.let { return it }

        val logging = HttpLoggingInterceptor().apply {
            level = HttpLoggingInterceptor.Level.BASIC
        }

        val client = OkHttpClient.Builder()
            .connectTimeout(15, TimeUnit.SECONDS)
            .readTimeout(15, TimeUnit.SECONDS)
            .addInterceptor { chain ->
                val reqBuilder = chain.request().newBuilder()
                bearerToken?.let { token ->
                    reqBuilder.addHeader("Authorization", "Bearer $token")
                }
                chain.proceed(reqBuilder.build())
            }
            .addInterceptor(logging)
            .build()

        val retrofit = Retrofit.Builder()
            .baseUrl("$baseUrl/")
            .client(client)
            .addConverterFactory(GsonConverterFactory.create(gson))
            .build()

        return retrofit.create(RetailApiService::class.java).also { cachedApi = it }
    }

    fun parseError(response: Response<*>): String {
        val raw = runCatching { response.errorBody()?.string() }.getOrNull()
        if (!raw.isNullOrBlank()) {
            val parsed = runCatching { gson.fromJson(raw, ApiErrorResponse::class.java) }.getOrNull()
            if (!parsed?.error.isNullOrBlank()) return parsed!!.error!!
            if (!parsed?.title.isNullOrBlank()) return parsed!!.title!!
        }
        return "Request failed (HTTP ${response.code()})"
    }
}