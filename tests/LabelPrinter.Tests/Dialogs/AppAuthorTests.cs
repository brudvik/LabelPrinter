namespace LabelPrinter.Tests;

/// <summary>The About box's author line: the name and address come from the project file.</summary>
public class AppAuthorTests
{
    [Fact]
    public void The_author_and_contact_address_are_built_into_the_app()
    {
        Assert.Equal("Kjell Arne Brudvik", AppAuthor.Name);
        Assert.Equal("kjell.arne.brudvik@gmail.com", AppAuthor.Contact);
    }
}
