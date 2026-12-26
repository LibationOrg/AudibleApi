using AudibleApi.Cryptography;
using Authoriz.TokenPersistenceFixtures;
using Dinah.Core.Net.Http;

namespace RecordsTests;

[TestClass]
public class GetRecordsAsync
{
	private const string SampleAccessToken = "Atna|access_token_characterization";
	private const string Asin = "B01N7Y3D6E";

	private class TestIdentityMaintainer : IIdentityMaintainer
	{
		public TestIdentityMaintainer(string? deviceType) => DeviceType = deviceType;

		public ISystemDateTime SystemDateTime => StaticSystemDateTime.Future;
		public Locale Locale => Localization.Get("us");
		public string? DeviceSerialNumber => "serial";
		public string? DeviceType { get; }
		public string? AmazonAccountId => "amazon id";

		public Task<AccessToken?> GetAccessTokenAsync()
			=> Task.FromResult<AccessToken?>(new AccessToken(SampleAccessToken, new DateTime(2200, 1, 1)));

		public Task<AdpToken?> GetAdpTokenAsync()
			=> Task.FromResult<AdpToken?>(new AdpToken(Fixtures.SampleAdpToken));

		public Task<PrivateKey?> GetPrivateKeyAsync()
			=> Task.FromResult<PrivateKey?>(new PrivateKey(Fixtures.SamplePrivateKey));
	}

	[TestMethod]
	public async Task android_device_type_includes_software_rev_on_sidecar_get()
	{
		var capturedUri = await CaptureSidecarGetUri(Resources.DeviceType);

		capturedUri.AbsolutePath.ShouldBe("/FionaCDEServiceEngine/sidecar");
		capturedUri.Query.ShouldBe($"?type=AUDI&key={Asin}&software_rev=1513291776");
	}

	[TestMethod]
	public async Task iphone_device_type_omits_software_rev_on_sidecar_get()
	{
		var capturedUri = await CaptureSidecarGetUri(DeviceRegistrationProfile.Mkb79IPhone.DeviceType);

		capturedUri.AbsolutePath.ShouldBe("/FionaCDEServiceEngine/sidecar");
		capturedUri.Query.ShouldBe($"?type=AUDI&key={Asin}");
		capturedUri.Query.ShouldNotContain("software_rev");
	}

	[TestMethod]
	[DataRow(null)]
	[DataRow("")]
	[DataRow("UNKNOWNDEVICE")]
	public async Task unknown_or_missing_device_type_omits_software_rev_on_sidecar_get(string? deviceType)
	{
		var capturedUri = await CaptureSidecarGetUri(deviceType);

		capturedUri.AbsolutePath.ShouldBe("/FionaCDEServiceEngine/sidecar");
		capturedUri.Query.ShouldBe($"?type=AUDI&key={Asin}");
		capturedUri.Query.ShouldNotContain("software_rev");
	}

	[TestMethod]
	public async Task not_found_means_the_book_has_no_records()
		=> (await GetRecords(HttpStatusCode.NotFound)).ShouldBeEmpty();

	[TestMethod]
	[DataRow(HttpStatusCode.Unauthorized)]
	[DataRow(HttpStatusCode.Forbidden)]
	[DataRow(HttpStatusCode.TooManyRequests)]
	[DataRow(HttpStatusCode.InternalServerError)]
	[DataRow(HttpStatusCode.ServiceUnavailable)]
	public async Task a_failed_request_throws_instead_of_looking_like_no_records(HttpStatusCode statusCode)
	{
		var ex = await Should.ThrowAsync<ApiErrorException>(() => GetRecords(statusCode));

		ex.Message.ShouldContain(Asin);
		ex.Message.ShouldContain(statusCode.ToString());
	}

	private static async Task<List<IRecord>> GetRecords(HttpStatusCode statusCode)
	{
		var handlerMock = Substitute.For<HttpClientHandler>();
		handlerMock
			.ProtectedMethod("SendAsync", Arg.Any<HttpRequestMessage>(), Arg.Any<CancellationToken>())
			.Returns(x => Task.FromResult(new HttpResponseMessage
			{
				StatusCode = statusCode,
				Content = new StringContent(""),
				RequestMessage = (HttpRequestMessage)x[0]
			}));

		return await new Api(new TestIdentityMaintainer(Resources.DeviceType), new HttpClientSharer(handlerMock)).GetRecordsAsync(Asin);
	}

	private static async Task<Uri> CaptureSidecarGetUri(string? deviceType)
	{
		Uri? capturedUri = null;
		var handlerMock = Substitute.For<HttpClientHandler>();
		handlerMock
			.ProtectedMethod("SendAsync", Arg.Any<HttpRequestMessage>(), Arg.Any<CancellationToken>())
			.Returns(x =>
			{
				var request = (HttpRequestMessage)x[0];
				capturedUri = request.RequestUri;
				return Task.FromResult(new HttpResponseMessage
				{
					StatusCode = HttpStatusCode.OK,
					Content = new StringContent("""{"payload":{"records":[]}}"""),
					RequestMessage = request
				});
			});

		var sharer = new HttpClientSharer(handlerMock);
		var api = new Api(new TestIdentityMaintainer(deviceType), sharer);

		await api.GetRecordsAsync(Asin);

		capturedUri.ShouldNotBeNull();
		return capturedUri;
	}
}
