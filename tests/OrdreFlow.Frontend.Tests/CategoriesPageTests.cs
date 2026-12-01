using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using OrdreFlow.Frontend.Models;
using OrdreFlow.Frontend.Pages;
using OrdreFlow.Frontend.Services;
using Xunit;

namespace OrdreFlow.Frontend.Tests;

// UC-15 Organize categories and visibility: categories and subcategories with a charged department and visibility.
public sealed class CategoriesPageTests : PageTestContext
{
    private readonly Guid service = Guid.NewGuid();
    private readonly Guid sales = Guid.NewGuid();
    private readonly Guid hr = Guid.NewGuid();
    private readonly Guid customers = Guid.NewGuid();
    private readonly Guid installations = Guid.NewGuid();
    private readonly Guid internalWork = Guid.NewGuid();
    private readonly Guid locked = Guid.NewGuid();

    public CategoriesPageTests()
    {
        Api.Json("api/departments/options", new ItemsResponse<DepartmentOptionResponse>([
            new(service, "Service"), new(sales, "Salg"), new(hr, "HR")]));
        // The manager manages Service and Salg, and only belongs to HR.
        Api.Json("api/departments", new ItemsResponse<DepartmentResponse>([
            new(service, "Service", true, [], []),
            new(sales, "Salg", true, [], []),
            new(hr, "HR", false, [], [])]));
        Api.Json("api/categories/plannable", new ItemsResponse<PlannableCategoryResponse>([
            Category(customers, "Kunder", service, "Service", visibleTo: [sales]),
            Category(installations, "Installationer", service, "Service", parent: customers, visibility: CategoryVisibility.Everyone),
            Category(internalWork, "Intern", service, "Service"),
            Category(locked, "Låst", sales, "Salg", isLocked: true)]));
        SignIn(Manager);
    }

    [Fact]
    public void ShowsCategoriesByChargedDepartmentWithSubcategoriesAndWhoCanSeeThem()
    {
        var page = RenderComponent<Categories>();

        page.WaitForAssertion(() =>
        {
            Assert.Equal(["Salg", "Service"], page.FindAll(".category-group > h2").Select(heading => heading.TextContent.Trim()));
            Assert.Equal(4, page.FindAll(".category-card").Count);

            var child = Assert.Single(page.FindAll(".category-children .category-card"));
            Assert.Contains("Installationer", child.TextContent);
            Assert.Contains("Synlig for: alle", child.TextContent);
            Assert.Contains("Synlig for: Service og Salg", CardOf(page, "Kunder").TextContent);
            Assert.Contains("Synlig for: kun Service", CardOf(page, "Intern").TextContent);
            Assert.Contains("Afdelingen er låst, fordi der er registreret tid.", CardOf(page, "Låst").TextContent);
        });
    }

    [Fact]
    public void OnlyTopLevelCategoriesOfferNewSubcategories()
    {
        var page = RenderComponent<Categories>();

        page.WaitForAssertion(() =>
        {
            Assert.NotEmpty(CardOf(page, "Kunder").QuerySelectorAll("button[aria-label='Opret underkategori under Kunder']"));
            Assert.Empty(CardOf(page, "Installationer").QuerySelectorAll("button[aria-label^='Opret underkategori']"));
        });
    }

    [Fact]
    public void ACategoryCanBeCreatedInOneOfTheManagedDepartmentsOnly()
    {
        Api.PostJson($"api/departments/{service:D}/categories", new CreatedResponse(Guid.NewGuid()));
        var page = RenderComponent<Categories>();

        page.WaitForElement("button.btn-primary").Click();
        var options = page.FindAll("#category-department option").Select(option => option.TextContent.Trim()).ToArray();
        Assert.Equal(["Vælg afdeling", "Service", "Salg"], options);

        page.Find("#category-name").Change("Reparationer");
        page.Find("#category-department").Change(service.ToString());
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            var body = Json(PostBody($"api/departments/{service:D}/categories"));
            Assert.Equal("Reparationer", body.GetProperty("name").GetString());
            Assert.Equal(CategoryVisibility.SelectedDepartments, body.GetProperty("visibility").GetString());
            Assert.Equal(JsonValueKind.Null, body.GetProperty("parentId").ValueKind);
            Assert.Contains("Kategorien \"Reparationer\" er oprettet.", page.Find("[role=status]").TextContent);
            Assert.Empty(page.FindAll("form"));
        });
    }

    [Fact]
    public void ASubcategoryIsCreatedUnderItsParentInTheParentsDepartmentWithTheSelectedDepartments()
    {
        Api.PostJson($"api/departments/{service:D}/categories", new CreatedResponse(Guid.NewGuid()));
        var page = RenderComponent<Categories>();

        page.WaitForElement("button[aria-label='Opret underkategori under Kunder']").Click();

        Assert.Contains("Opret underkategori", page.Find("#editor-title").TextContent);
        Assert.Contains("Underkategori af Kunder", page.Find("form").TextContent.Replace("\n", " ").Replace("  ", " "));
        Assert.Empty(page.FindAll("#category-department"));

        page.Find("#category-name").Change("Service af skærme");
        PickerChoice(page, "Salg").Change(true);
        PickerChoice(page, "HR").Change(true);
        PickerChoice(page, "HR").Change(false);
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            var body = Json(PostBody($"api/departments/{service:D}/categories"));
            Assert.Equal(customers, body.GetProperty("parentId").GetGuid());
            Assert.Equal(CategoryVisibility.SelectedDepartments, body.GetProperty("visibility").GetString());
            Assert.Equal(new[] { sales }, body.GetProperty("visibleDepartmentIds").EnumerateArray().Select(id => id.GetGuid()));
            Assert.Contains("Underkategorien \"Service af skærme\" er oprettet.", page.Find("[role=status]").TextContent);
        });
    }

    [Fact]
    public void VisibleToEveryoneHidesTheDepartmentsAndSendsNone()
    {
        Api.PostJson($"api/departments/{service:D}/categories", new CreatedResponse(Guid.NewGuid()));
        var page = RenderComponent<Categories>();

        page.WaitForElement("button.btn-primary").Click();
        Assert.NotEmpty(page.FindAll(".department-picker"));
        page.Find("#category-name").Change("Fælles");
        page.Find("#category-department").Change(service.ToString());
        page.Find("input[type=radio][value=Everyone]").Change(CategoryVisibility.Everyone);

        Assert.Empty(page.FindAll(".department-picker"));
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            var body = Json(PostBody($"api/departments/{service:D}/categories"));
            Assert.Equal(CategoryVisibility.Everyone, body.GetProperty("visibility").GetString());
            Assert.Equal(JsonValueKind.Null, body.GetProperty("visibleDepartmentIds").ValueKind);
        });
    }

    [Fact]
    public void TheChargedDepartmentIsOnlySentWhenItChanges()
    {
        Api.Accept(HttpMethod.Put, $"api/categories/{internalWork:D}");
        var page = RenderComponent<Categories>();

        page.WaitForElement("button[aria-label='Rediger kategorien Intern']").Click();
        page.Find("#category-name").Change("Intern drift");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            var renamed = Json(PutBody(internalWork));
            Assert.Equal("Intern drift", renamed.GetProperty("name").GetString());
            Assert.Equal(JsonValueKind.Null, renamed.GetProperty("departmentId").ValueKind);
            Assert.Equal(JsonValueKind.Null, renamed.GetProperty("reviewerIds").ValueKind);
            Assert.Empty(page.FindAll("form"));
        });

        // The test API keeps answering with the original list, so the category is opened again by its old name.
        page.WaitForElement("button[aria-label='Rediger kategorien Intern']").Click();
        page.Find("#category-department").Change(sales.ToString());
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Equal(sales, Json(PutBody(internalWork)).GetProperty("departmentId").GetGuid()));
    }

    [Fact]
    public void TheChargedDepartmentCannotBeChangedOnceTimeIsRegistered()
    {
        var page = RenderComponent<Categories>();

        page.WaitForElement("button[aria-label='Rediger kategorien Låst']").Click();

        Assert.True(page.Find("#category-department").HasAttribute("disabled"));
        Assert.Contains("Afdelingen kan ikke ændres, fordi der er registreret tid", page.Find(".field-hint").TextContent);
    }

    [Fact]
    public void ASubcategoryCannotChooseItsOwnDepartment()
    {
        var page = RenderComponent<Categories>();

        page.WaitForElement("button[aria-label='Rediger kategorien Installationer']").Click();

        Assert.Contains("Rediger underkategori", page.Find("#editor-title").TextContent);
        Assert.Empty(page.FindAll("#category-department"));
        Assert.Contains("aldrig synlig for flere end sin overordnede kategori", page.Find(".visibility-field").TextContent);
    }

    [Fact]
    public void TheChargedDepartmentIsNotOfferedAsAnExtraVisibleDepartment()
    {
        var page = RenderComponent<Categories>();

        page.WaitForElement("button[aria-label='Rediger kategorien Kunder']").Click();

        var offered = page.FindAll(".department-picker .choice span").Select(label => label.TextContent.Trim()).ToArray();
        Assert.Equal(["Salg", "HR"], offered);
        Assert.True(PickerChoice(page, "Salg").HasAttribute("checked"));
        Assert.False(PickerChoice(page, "HR").HasAttribute("checked"));
    }

    [Theory]
    [InlineData("ChargedDepartmentLocked", HttpStatusCode.BadRequest, "Afdelingen kan ikke ændres, fordi der er registreret tid")]
    [InlineData("ReviewerDepartmentForbidden", HttpStatusCode.Forbidden, "godkendere skal høre til den nye afdeling")]
    [InlineData("WorkPlanningForbidden", HttpStatusCode.Forbidden, "Du kan kun organisere kategorier i afdelinger, du administrerer")]
    [InlineData("SomethingNew", HttpStatusCode.BadRequest, "From the API")]
    public void ServerErrorsAreShownInDanishAndKeepTheEditorOpen(string code, HttpStatusCode status, string message)
    {
        Api.Fail(HttpMethod.Put, $"api/categories/{internalWork:D}", status, new ApiError(code, "From the API"));
        var page = RenderComponent<Categories>();

        page.WaitForElement("button[aria-label='Rediger kategorien Intern']").Click();
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            Assert.Contains(message, page.Find("form [role=alert]").TextContent);
            Assert.False(page.Find("form button[type=submit]").HasAttribute("disabled"));
            Assert.Equal("Intern", page.Find("#category-name").GetAttribute("value"));
        });
    }

    [Fact]
    public void AnEmptyNameIsRejectedBeforeAnythingIsSent()
    {
        var page = RenderComponent<Categories>();

        page.WaitForElement("button.btn-primary").Click();
        page.Find("#category-department").Change(service.ToString());
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("Angiv et navn.", page.Markup));
        Assert.DoesNotContain(Api.Requests, request => request.Method == HttpMethod.Post);
    }

    [Fact]
    public void EmployeesWithoutPlanningAccessGetNoEditorAndLoadNothing()
    {
        SignIn(new EmployeeResponse(Guid.NewGuid(), "Medarbejder", "employee@example.com", null, "Active", DateTime.UtcNow, ["Employee"]));

        var page = RenderComponent<Categories>();

        Assert.Contains("Du har ikke adgang til at organisere kategorier.", page.Markup);
        Assert.Empty(page.FindAll("button.btn-primary"));
        Assert.DoesNotContain(Api.Requests, request => request.Path.StartsWith("api/categories") || request.Path.StartsWith("api/departments"));
    }

    private void SignIn(EmployeeResponse user) =>
        Services.GetRequiredService<AuthState>().SetUserAsync(user).GetAwaiter().GetResult();

    private PlannableCategoryResponse Category(Guid id, string name, Guid department, string departmentName,
        Guid? parent = null, string visibility = CategoryVisibility.SelectedDepartments,
        IReadOnlyList<Guid>? visibleTo = null, bool isLocked = false) =>
        new(id, name, null, department, departmentName, false, "Active", [], null, parent, visibility, visibleTo ?? [], isLocked);

    private static AngleSharp.Dom.IElement CardOf(IRenderedComponent<Categories> page, string name) =>
        page.FindAll(".category-card").Single(card => card.QuerySelector(".category-name")!.TextContent.Trim() == name);

    private static AngleSharp.Dom.IElement PickerChoice(IRenderedComponent<Categories> page, string department) =>
        page.FindAll(".department-picker .choice")
            .Single(choice => choice.TextContent.Trim() == department)
            .QuerySelector("input")!;

    private string PostBody(string path) =>
        Api.Requests.Last(request => request.Method == HttpMethod.Post && request.Path == path).Body!;

    private string PutBody(Guid category) =>
        Api.Requests.Last(request => request.Method == HttpMethod.Put && request.Path == $"api/categories/{category:D}").Body!;

    private static JsonElement Json(string body) => JsonDocument.Parse(body).RootElement;
}
