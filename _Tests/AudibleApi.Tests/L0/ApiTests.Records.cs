using AudibleApi.Cryptography;
using Authoriz.TokenPersistenceFixtures;
using Dinah.Core.Net.Http;

namespace RecordsTests;

[TestClass]
public class GetRecordsAsync
{
	private const string SampleAccessToken = "Atna|access_token_characterization";

	private class TestIdentityMaintainer : IIdentityMaintainer
	{
		public ISystemDateTime SystemDateTime => StaticSystemDateTime.Future;
		public Locale Locale => Localization.Get("us");
		public string? DeviceSerialNumber => "serial";
		public string? DeviceType => Resources.DeviceType;
		public string? AmazonAccountId => "amazon id";

		public Task<AccessToken?> GetAccessTokenAsync()
			=> Task.FromResult<AccessToken?>(new AccessToken(SampleAccessToken, new DateTime(2200, 1, 1)));

		public Task<AdpToken?> GetAdpTokenAsync()
			=> Task.FromResult<AdpToken?>(new AdpToken(Fixtures.SampleAdpToken));

		public Task<PrivateKey?> GetPrivateKeyAsync()
			=> Task.FromResult<PrivateKey?>(new PrivateKey(Fixtures.SamplePrivateKey));
	}

	[TestMethod]
	public async Task includes_software_rev_on_sidecar_get()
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
		var api = new Api(new TestIdentityMaintainer(), sharer);

		await api.GetRecordsAsync("B01N7Y3D6E");

		capturedUri.ShouldNotBeNull();
		capturedUri.AbsolutePath.ShouldBe("/FionaCDEServiceEngine/sidecar");
		capturedUri.Query.ShouldContain("type=AUDI");
		capturedUri.Query.ShouldContain("key=B01N7Y3D6E");
		capturedUri.Query.ShouldContain($"software_rev={Resources.SidecarSoftwareRev}");
		Resources.SidecarSoftwareRev.ShouldBe("1513291776");
	}
}
