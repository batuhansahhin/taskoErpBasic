namespace ErpLite.Web.AcceptanceTests.Pages;

public class ManualStockEntryPage(IPage page) : BasePage(page)
{
    public override string PagePath => $"{BaseUrl}/stok/manuel-giris";

    public async Task LoginAndOpenAsync()
    {
        await Page.GotoAsync($"{BaseUrl}/login");
        await Page.FillAsync("#email", "administrator@localhost");
        await Page.FillAsync("#password", "Administrator1!");
        await Page.Locator("button[type='submit']").ClickAsync();
        await Page.GetByRole(AriaRole.Link, new() { Name = "Log out" }).WaitForAsync();
        await GotoAsync();
    }

    public async Task AssertListAndFormVisibleAsync()
    {
        await Assertions.Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Manuel Giriş" })).ToBeVisibleAsync();
        await Assertions.Expect(Page.Locator("#stock-entry-form")).ToBeVisibleAsync();
        await Assertions.Expect(Page.Locator("#stock-entry-list")).ToBeVisibleAsync();
        await Assertions.Expect(Page.Locator("#stock-entry-save")).ToBeVisibleAsync();
    }
}
