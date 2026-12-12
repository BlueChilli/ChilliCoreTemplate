using ChilliCoreTemplate.Models;
using ChilliSource.Cloud.Core;
using ChilliSource.Cloud.Core.Email;
using ChilliSource.Core.Extensions;
using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Xunit;

namespace ChilliCoreTemplate.Tests;

public class CommonLibraryTests
{
    [Fact]
    public void ToFormattedTime_Uses_12_Hour_Clock_With_AmPm()
    {
        var time = new DateTime(2024, 1, 1, 14, 30, 0).ToFormattedTime();
        Assert.StartsWith("02:30", time);
        Assert.DoesNotContain("14", time);
    }

    [Theory]
    [InlineData("Fees (incl. tax) apply", true, "(incl. tax)")]
    [InlineData("Fees incl tax apply", false, "(incl. tax)")]
    [InlineData("Pay in C++ today", true, "C++")]
    [InlineData("Hello World", true, "nothing", "world")]
    [InlineData("Helloworld", false, "world")]
    [InlineData("Hello", false)]
    [InlineData(null, false, "x")]
    public void ContainsWords_Matches_Whole_Words_Literally(string s, bool expected, params string[] words)
    {
        Assert.Equal(expected, s.ContainsWords(words));
    }

    [Theory]
    [InlineData("Acme Pty. Ltd.", true, "Ltd.")]
    [InlineData("Acme Pty Ltdx", false, "Ltd.")]
    [InlineData("Acme Ltd Pty", false, "Ltd")]
    public void EndsWithWords_Matches_Final_Word_Literally(string s, bool expected, params string[] words)
    {
        Assert.Equal(expected, s.EndsWithWords(words));
    }

    [Fact]
    public void ValidEmail_Skips_Null_And_Empty_Arguments()
    {
        Assert.Equal("second@example.com", EmailExtensions.ValidEmail(null, "", "second@example.com"));
    }

    [Theory]
    [InlineData("first@example.com; second@example.com", "first@example.com")]
    [InlineData("first@example.com (work)", "first@example.com")]
    [InlineData("not an email", null)]
    public void ValidEmail_Takes_First_Valid_Part(string input, string expected)
    {
        Assert.Equal(expected, EmailExtensions.ValidEmail(input));
    }

    [Fact]
    public void ExtractGuid_Returns_Null_For_Null_Or_No_Guid()
    {
        Assert.Null(((string)null).ExtractGuid());
        Assert.Null("no guid here".ExtractGuid());
        Assert.Equal(Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"), "id=0f8fad5b-d9cb-469f-a165-70867728950e&x=1".ExtractGuid());
    }

    [Theory]
    [InlineData("Smith, John", "John", "Smith")]
    [InlineData("John Michael Smith", "John Michael", "Smith")]
    public void GetFirstName_GetLastName_Split_Full_Name(string fullName, string first, string last)
    {
        Assert.Equal(first, fullName.GetFirstName());
        Assert.Equal(last, fullName.GetLastName());
    }

    [Fact]
    public void ToPagedList_From_PagedList_Keeps_Source_Paging()
    {
        var source = Enumerable.Range(1, 45).ToPagedList(2, 10);
        var mapped = source.Select(x => x.ToString()).ToPagedList(source);

        Assert.Equal(source.PageCount, mapped.PageCount);
        Assert.Equal(source.CurrentPage, mapped.CurrentPage);
        Assert.Equal(source.PageSize, mapped.PageSize);
        Assert.Equal(source.TotalCount, mapped.TotalCount);
        Assert.Equal(new[] { "11", "12", "13", "14", "15", "16", "17", "18", "19", "20" }, mapped.ToArray());
    }

    private enum Colour { Red = 1, Blue = 2 }

    private class EnumModel
    {
        [ValidEnumValue]
        public Colour? Colour { get; set; }
    }

    [Fact]
    public void ValidEnumValue_Accepts_Null_And_Defined_Values_And_Rejects_Undefined()
    {
        bool IsValid(Colour? value)
        {
            var model = new EnumModel { Colour = value };
            return Validator.TryValidateObject(model, new ValidationContext(model), null, validateAllProperties: true);
        }

        Assert.True(IsValid(null));
        Assert.True(IsValid(Colour.Blue));
        Assert.False(IsValid((Colour)7));
    }
}
