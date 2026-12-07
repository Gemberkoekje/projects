package nl.gemberkoekje.gemberfit.api

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.serialization.KSerializer
import kotlinx.serialization.SerializationException
import okhttp3.HttpUrl
import okhttp3.HttpUrl.Companion.toHttpUrlOrNull
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import java.io.IOException
import java.util.concurrent.TimeUnit

/** How a call to the backend ended. */
sealed interface ApiResult<out T> {
    data class Ok<T>(val value: T) : ApiResult<T>

    /** 401: the device token is wrong. */
    data object Unauthorized : ApiResult<Nothing>

    /** Any other answer than 200: a 400 says why in [body]. */
    data class Refused(val code: Int, val body: String) : ApiResult<Nothing>

    /** No answer: not at home and no Tailscale, the server down, or no network. */
    data class Unreachable(val reason: String) : ApiResult<Nothing>
}

/** The one call the sync needs, so the sync can be tested without a server. */
fun interface IngestApi {
    suspend fun ingest(request: IngestRequest): ApiResult<IngestReceipt>
}

/** The GemberFit backend at [baseUrl], with the phone's device [token] on every call. */
class GemberFitApi(
    private val baseUrl: HttpUrl,
    private val token: String,
    private val client: OkHttpClient = DefaultClient,
) : IngestApi {

    override suspend fun ingest(request: IngestRequest): ApiResult<IngestReceipt> {
        val body = ApiJson.encodeToString(IngestRequest.serializer(), request).toRequestBody(JsonType)
        return call(Request.Builder().url(url("api/ingest")).post(body), IngestReceipt.serializer())
    }

    suspend fun status(): ApiResult<SyncStatus> =
        call(Request.Builder().url(url("api/status")).get(), SyncStatus.serializer())

    /** Today's plan (PLAN.md D40); the backend makes it first when there is none yet. */
    suspend fun plan(): ApiResult<PlanDto> =
        call(Request.Builder().url(url("api/plan")).get(), PlanDto.serializer())

    /** The whole library for Oefeningen (D51), with the user's equipment and current rungs. */
    suspend fun exercises(): ApiResult<ExerciseListDto> =
        call(Request.Builder().url(url("api/exercises")).get(), ExerciseListDto.serializer())

    /** Sends queued events (D43); a 200 means they are stored and may leave the queue. */
    suspend fun postEvents(request: EventsRequest): ApiResult<EventsReceipt> {
        val body = ApiJson.encodeToString(EventsRequest.serializer(), request).toRequestBody(JsonType)
        return call(Request.Builder().url(url("api/events")).post(body), EventsReceipt.serializer())
    }

    suspend fun putProfile(profile: ProfileDto): ApiResult<ProfileDto> {
        val body = ApiJson.encodeToString(ProfileDto.serializer(), profile).toRequestBody(JsonType)
        return call(Request.Builder().url(url("api/profile")).put(body), ProfileDto.serializer())
    }

    private fun url(path: String): HttpUrl = baseUrl.newBuilder().addPathSegments(path).build()

    private suspend fun <T> call(builder: Request.Builder, serializer: KSerializer<T>): ApiResult<T> =
        withContext(Dispatchers.IO) {
            val request = builder.header("Authorization", "Bearer $token").build()
            try {
                client.newCall(request).execute().use { response ->
                    val text = response.body.string()
                    when (response.code) {
                        200 -> ApiResult.Ok(ApiJson.decodeFromString(serializer, text))
                        401 -> ApiResult.Unauthorized
                        else -> ApiResult.Refused(response.code, text)
                    }
                }
            } catch (e: IOException) {
                ApiResult.Unreachable(e.message ?: e.javaClass.simpleName)
            } catch (e: SerializationException) {
                // A 200 that isn't GemberFit's answer: something else answers at this address.
                ApiResult.Refused(200, e.message ?: "unexpected answer")
            } catch (e: IllegalArgumentException) {
                ApiResult.Refused(200, e.message ?: "unexpected answer")
            }
        }

    companion object {
        private val JsonType = "application/json".toMediaType()

        /** Long enough for a week of heart rate in one upload. */
        val DefaultClient: OkHttpClient = OkHttpClient.Builder()
            .connectTimeout(15, TimeUnit.SECONDS)
            .readTimeout(60, TimeUnit.SECONDS)
            .writeTimeout(60, TimeUnit.SECONDS)
            .build()

        /** [text] as a server address, or null when it isn't an http(s) address. */
        fun parseBaseUrl(text: String): HttpUrl? {
            val url = text.trim().toHttpUrlOrNull() ?: return null
            return url.newBuilder().encodedPath(url.encodedPath.trimEnd('/') + "/").build()
        }
    }
}
