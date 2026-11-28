using ChilliCoreTemplate.Data;
using Xunit;

namespace ChilliCoreTemplate.Tests;

public class IndexHelperTests
{
    [Fact]
    public void EachWordOfAMultiWordStringGetsAnIndex()
    {
        var result = IndexHelper.WordIndexesForAlphaNumericSorting("Mary Jane Smith");

        Assert.Equal([
            IndexHelper.IndexForAlphaNumericSorting("Mary"),
            IndexHelper.IndexForAlphaNumericSorting("Jane"),
            IndexHelper.IndexForAlphaNumericSorting("Smith")], result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Smith")]
    [InlineData("J Smith")]
    public void ASingleWordNeedsNoWordIndexes(string s)
    {
        //The full-string index already covers a single word, and a lone initial is dropped.
        Assert.Empty(IndexHelper.WordIndexesForAlphaNumericSorting(s));
    }

    [Theory]
    [InlineData("J R Smith", "JR", "Smith")]
    [InlineData("Smith J R", "Smith", "JR")]
    [InlineData("A Smith B Jones", "Smith", "Jones")]
    [InlineData("Mary  Smith", "Mary", "Smith")]
    public void RunsOfSingleCharactersJoinIntoOneWord(string s, string first, string second)
    {
        var result = IndexHelper.WordIndexesForAlphaNumericSorting(s);

        Assert.Equal([IndexHelper.IndexForAlphaNumericSorting(first), IndexHelper.IndexForAlphaNumericSorting(second)], result);
    }
}
