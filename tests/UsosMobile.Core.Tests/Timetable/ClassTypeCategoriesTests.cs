using UsosMobile.Core.Timetable;

namespace UsosMobile.Core.Tests.Timetable;

public class ClassTypeCategoriesTests
{
    [Theory]
    [InlineData("WYK", ClassTypeCategory.Lecture)]
    [InlineData("wyk", ClassTypeCategory.Lecture)]
    [InlineData(" LAB ", ClassTypeCategory.Lab)]
    [InlineData("CW", ClassTypeCategory.Exercise)]
    [InlineData("LEKT", ClassTypeCategory.Exercise)]
    [InlineData("PROJ", ClassTypeCategory.Seminar)]
    [InlineData("SEM", ClassTypeCategory.Seminar)]
    [InlineData("XYZ", ClassTypeCategory.Other)]
    [InlineData("", ClassTypeCategory.Other)]
    [InlineData(null, ClassTypeCategory.Other)]
    public void FromClassTypeId_Kategoria(string? classTypeId, ClassTypeCategory expected)
    {
        Assert.Equal(expected, ClassTypeCategories.FromClassTypeId(classTypeId));
    }
}
