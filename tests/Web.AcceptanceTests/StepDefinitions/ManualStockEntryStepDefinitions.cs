namespace ErpLite.Web.AcceptanceTests.StepDefinitions;

[Binding]
public sealed class ManualStockEntryStepDefinitions(ManualStockEntryPage page)
{
    [BeforeFeature("ManualStockEntry")]
    public static async Task BeforeFeature(IObjectContainer container)
    {
        var context = await PlaywrightSetup.Browser.NewContextAsync();
        var browserPage = await context.NewPageAsync();
        container.RegisterInstanceAs(context);
        container.RegisterInstanceAs(new ManualStockEntryPage(browserPage));
    }

    [AfterFeature]
    public static async Task AfterFeature(IObjectContainer container)
    {
        var context = container.Resolve<IBrowserContext>();
        await context.DisposeAsync();
    }

    [Given("a signed-in user opens the manual stock entry page")]
    public Task GivenASignedInUserOpensThePage() => page.LoginAndOpenAsync();

    [Then("the shared document list and form are visible")]
    public Task ThenTheSharedDocumentListAndFormAreVisible() => page.AssertListAndFormVisibleAsync();
}
