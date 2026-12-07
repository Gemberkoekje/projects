package nl.gemberkoekje.gemberfit.api

import kotlinx.coroutines.test.runTest
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import mockwebserver3.MockResponse
import mockwebserver3.MockWebServer
import nl.gemberkoekje.gemberfit.sync.resting
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import java.time.Instant

class GemberFitApiTest {
    private val server = MockWebServer()

    @Before
    fun setUp() = server.start()

    @After
    fun tearDown() = server.close()

    private fun api() = GemberFitApi(server.url("/"), "device-token")

    private fun answer(code: Int, body: String) =
        server.enqueue(MockResponse.Builder().code(code).body(body).build())

    @Test
    fun ingest_posts_the_batch_as_json_with_the_device_token() = runTest {
        answer(200, """{"records":1,"stepHours":0,"deleted":1}""")

        val result = api().ingest(
            IngestRequest(records = listOf(resting("rest-1", Instant.parse("2026-12-05T00:00:00Z"))), deleted = listOf("gone")),
        )

        assertEquals(ApiResult.Ok(IngestReceipt(1, 0, 1)), result)
        val request = server.takeRequest()
        assertEquals("POST", request.method)
        assertEquals("/api/ingest", request.url.encodedPath)
        assertEquals("Bearer device-token", request.headers["Authorization"])
        val json = ApiJson.parseToJsonElement(request.body!!.utf8()).jsonObject
        val record = json["records"]!!.jsonArray.single().jsonObject
        assertEquals("restingHeartRate", record["type"]!!.jsonPrimitive.content)
        assertEquals("rest-1", record["id"]!!.jsonPrimitive.content)
        assertEquals("gone", json["deleted"]!!.jsonArray.single().jsonPrimitive.content)
    }

    @Test
    fun a_wrong_device_token_is_unauthorized() = runTest {
        answer(401, "")

        assertEquals(ApiResult.Unauthorized, api().status())
    }

    @Test
    fun a_refused_batch_keeps_the_reason() = runTest {
        answer(400, """{"errors":["minutes must have 60 entries"]}""")

        val result = api().ingest(IngestRequest())

        assertEquals(ApiResult.Refused(400, """{"errors":["minutes must have 60 entries"]}"""), result)
    }

    @Test
    fun a_page_that_is_not_gemberfit_is_refused() = runTest {
        answer(200, "<html>router login</html>")

        assertTrue(api().status() is ApiResult.Refused)
    }

    @Test
    fun no_server_is_unreachable() = runTest {
        val url = server.url("/")
        server.close()

        assertTrue(GemberFitApi(url, "device-token").status() is ApiResult.Unreachable)
    }

    @Test
    fun the_status_is_read_from_api_status() = runTest {
        answer(200, """{"types":[{"type":"heartRate","count":3,"latest":"2026-12-05T09:01:00+01:00"}]}""")

        val result = api().status()

        assertEquals(ApiResult.Ok(SyncStatus(listOf(TypeStatus("heartRate", 3, "2026-12-05T09:01:00+01:00")))), result)
        assertEquals("/api/status", server.takeRequest().url.encodedPath)
    }

    @Test
    fun the_status_carries_the_maximum_heart_rate_in_use() = runTest {
        answer(200, """{"types":[],"maxHeartRate":{"value":186,"source":"measured"}}""")

        val result = api().status()

        assertEquals(ApiResult.Ok(SyncStatus(emptyList(), MaxHeartRateDto(186, "measured"))), result)
        assertEquals(186, MaxHeartRateDto(186, "measured").measured)
    }

    @Test
    fun a_status_without_a_maximum_is_read_as_none() = runTest {
        answer(200, """{"types":[]}""")

        val result = api().status()

        assertEquals(ApiResult.Ok(SyncStatus(emptyList(), MaxHeartRateDto())), result)
        assertEquals(0, MaxHeartRateDto().measured)
        assertEquals(0, MaxHeartRateDto(185, "default").measured)
    }

    @Test
    fun the_profile_is_put_to_api_profile() = runTest {
        answer(200, """{"age":40,"maxHeartRateOverride":0,"strengthPerWeek":3}""")

        val result = api().putProfile(ProfileDto(age = 40, maxHeartRateOverride = 0, strengthPerWeek = 3, hasRing = true))

        // A backend from before D46 answers without the equipment: it reads as switched off.
        assertEquals(ApiResult.Ok(ProfileDto(40, 0, 3)), result)
        val request = server.takeRequest()
        assertEquals("PUT", request.method)
        assertEquals("/api/profile", request.url.encodedPath)
        val json = ApiJson.parseToJsonElement(request.body!!.utf8()).jsonObject
        assertEquals("40", json["age"]!!.jsonPrimitive.content)
        assertEquals("0", json["maxHeartRateOverride"]!!.jsonPrimitive.content)
        assertEquals("3", json["strengthPerWeek"]!!.jsonPrimitive.content)
        assertEquals("true", json["hasRing"]!!.jsonPrimitive.content)
        assertEquals("false", json["hasBand"]!!.jsonPrimitive.content)
        assertEquals("false", json["hasDoorAnchor"]!!.jsonPrimitive.content)
        assertEquals("false", json["hasMat"]!!.jsonPrimitive.content)
    }

    @Test
    fun the_plan_is_got_from_api_plan_with_the_device_token() = runTest {
        answer(200, """{"date":"2026-12-07","version":3,"kind":"rest","readiness":21}""")

        val result = api().plan()

        assertEquals(ApiResult.Ok(PlanDto(date = "2026-12-07", version = 3, kind = PlanKind.Rest, readiness = 21)), result)
        val request = server.takeRequest()
        assertEquals("GET", request.method)
        assertEquals("/api/plan", request.url.encodedPath)
        assertEquals("Bearer device-token", request.headers["Authorization"])
    }

    @Test
    fun the_library_is_got_from_api_exercises_with_the_device_token() = runTest {
        answer(200, """{"exercises":[{"id":"push-wall","name":"Push-ups tegen de muur","pattern":"push","level":1,"available":true,"current":true}]}""")

        val result = api().exercises()

        val exercise = LibraryExerciseDto(id = "push-wall", name = "Push-ups tegen de muur", pattern = ExercisePattern.Push, level = 1, available = true, current = true)
        assertEquals(ApiResult.Ok(ExerciseListDto(listOf(exercise))), result)
        val request = server.takeRequest()
        assertEquals("GET", request.method)
        assertEquals("/api/exercises", request.url.encodedPath)
        assertEquals("Bearer device-token", request.headers["Authorization"])
    }

    @Test
    fun events_are_posted_to_api_events_with_the_device_token() = runTest {
        answer(200, """{"sessions":1,"feelFines":1,"planVersion":4}""")

        val result = api().postEvents(
            EventsRequest(
                sessions = listOf(SessionLogDto(id = "s-1", outcome = SessionOutcome.Stopped, stop = SessionStopDto(StopReason.Unwell, 61, "push-wall"))),
                feelFines = listOf(FeelFineDto("f-1", "2026-12-07T12:00:00+01:00")),
            ),
        )

        assertEquals(ApiResult.Ok(EventsReceipt(1, 1, 4)), result)
        val request = server.takeRequest()
        assertEquals("POST", request.method)
        assertEquals("/api/events", request.url.encodedPath)
        assertEquals("Bearer device-token", request.headers["Authorization"])
        val json = ApiJson.parseToJsonElement(request.body!!.utf8()).jsonObject
        val session = json["sessions"]!!.jsonArray.single().jsonObject
        assertEquals("stopped", session["outcome"]!!.jsonPrimitive.content)
        assertEquals("unwell", session["stop"]!!.jsonObject["reason"]!!.jsonPrimitive.content)
        assertEquals("f-1", json["feelFines"]!!.jsonArray.single().jsonObject["id"]!!.jsonPrimitive.content)
    }

    @Test
    fun a_server_address_keeps_its_path_and_gains_a_slash() {
        assertEquals("https://example.lan/gemberfit/", GemberFitApi.parseBaseUrl(" https://example.lan/gemberfit ").toString())
        assertEquals("https://example.lan/", GemberFitApi.parseBaseUrl("https://example.lan").toString())
    }

    @Test
    fun a_server_address_must_be_http() {
        assertNull(GemberFitApi.parseBaseUrl("gemberfit.lan"))
        assertNull(GemberFitApi.parseBaseUrl("ftp://gemberfit.lan"))
    }
}
