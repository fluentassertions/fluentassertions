using System;
using System.Linq;
using System.Linq.Expressions;
using FluentAssertions.Formatting;
using Xunit;
using Xunit.Sdk;

namespace FluentAssertions.Specs.Formatting;

public class PredicateLambdaExpressionValueFormatterSpecs
{
    private readonly PredicateLambdaExpressionValueFormatter formatter = new();

    [Fact]
    public void Constructor_expression_with_argument_can_be_formatted()
    {
        // Arrange
        Expression expression = (string arg) => new TestItem { Value = arg };

        // Act
        string result = Formatter.ToString(expression);

        // Assert
        result.Should().Be("new TestItem() {Value = arg}");
    }

    [Fact]
    public void Constructor_expression_can_be_simplified()
    {
        // Arrange
        string value = "foo";
        Expression expression = () => new TestItem { Value = value };

        // Act
        string result = Formatter.ToString(expression);

        // Assert
        result.Should().Be("new TestItem() {Value = \"foo\"}");
    }

    private sealed class TestItem
    {
        public string Value { get; set; }
    }

    [Fact]
    public void When_first_level_properties_are_tested_for_equality_against_constants_then_output_should_be_readable()
    {
        // Act
        string result = Format(a => a.Text == "foo" && a.Number == 123);

        // Assert
        result.Should().Be("(a.Text == \"foo\") AndAlso (a.Number == 123)");
    }

    [Fact]
    public void
        When_first_level_properties_are_tested_for_equality_against_constant_expressions_then_output_should_contain_values_of_constant_expressions()
    {
        // Arrange
        var expectedText = "foo";
        var expectedNumber = 123;

        // Act
        string result = Format(a => a.Text == expectedText && a.Number == expectedNumber);

        // Assert
        result.Should().Be("(a.Text == \"foo\") AndAlso (a.Number == 123)");
    }

    [Fact]
    public void When_more_than_two_conditions_are_joined_with_and_operator_then_output_should_not_have_nested_parenthesis()
    {
        // Act
        string result = Format(a => a.Text == "123" && a.Number >= 0 && a.Number <= 1000);

        // Assert
        result.Should().Be("(a.Text == \"123\") AndAlso (a.Number >= 0) AndAlso (a.Number <= 1000)");
    }

    [Fact]
    public void When_condition_contains_extension_method_then_extension_method_must_be_formatted()
    {
        // Act
        string result = Format(a => a.TextIsNotBlank() && a.Number >= 0 && a.Number <= 1000);

        // Assert
        result.Should().Be("a.TextIsNotBlank() AndAlso (a.Number >= 0) AndAlso (a.Number <= 1000)");
    }

    [Fact]
    public void When_condition_contains_linq_extension_method_then_extension_method_must_be_formatted()
    {
        // Arrange
        int[] allowed = [1, 2, 3];

        // Act
        string result = Format<int>(a => Enumerable.Contains(allowed, a));

        // Assert
        result.Should().Be("value(System.Int32[]).Contains(a)");
    }

#if NET6_0_OR_GREATER
#pragma warning disable RCS1196 // Do not call MemoryExtensions.Contains as extension method. This is to exercise first-class spans
    [Fact]
    public void Methods_using_ReadOnlySpan_can_be_formatted()
    {
        // Arrange
        int[] allowed = [1, 2, 3];

        // Act
        string result = Format<int>(a => MemoryExtensions.Contains(allowed, a));

        // Assert
        result.Should().Match("*.Contains(a)");
    }
#pragma warning restore RCS1196
#endif

    [Fact]
    public void When_predicate_compares_ushort_property_then_output_should_not_show_convert()
    {
        // Act
        string result = Format<SomeNumericClass>(a => a.UShortNumber < 32 && a.UShortNumber > 45);

        // Assert
        result.Should().Be("(a.UShortNumber < 32) AndAlso (a.UShortNumber > 45)");
    }

    [Fact]
    public void When_predicate_compares_short_property_then_output_should_not_show_convert()
    {
        // Act
        string result = Format<SomeNumericClass>(a => a.ShortNumber < 32 && a.ShortNumber > 45);

        // Assert
        result.Should().Be("(a.ShortNumber < 32) AndAlso (a.ShortNumber > 45)");
    }

    [Fact]
    public void When_predicate_compares_byte_property_then_output_should_not_show_convert()
    {
        // Act
        string result = Format<SomeNumericClass>(a => a.ByteNumber < 32 && a.ByteNumber > 45);

        // Assert
        result.Should().Be("(a.ByteNumber < 32) AndAlso (a.ByteNumber > 45)");
    }

    [Fact]
    public void When_constant_does_not_fit_in_the_narrower_type_then_convert_should_be_kept()
    {
        // Arrange: 300 cannot be written as a literal in this comparison (CS0652),
        // so it goes through a captured local, which the constant-reduction step
        // folds back to the constant 300 before the Convert handling runs.
        int limit = 300;

        // Act
        string result = Format<SomeNumericClass>(a => a.ByteNumber < limit);

        // Assert
        result.Should().Be("(Convert(a.ByteNumber, Int32) < 300)");
    }

#pragma warning disable SA1131 // Constant on the left exercises the mirrored Convert-stripping path
    [Fact]
    public void When_constant_is_on_the_left_then_output_should_not_show_convert()
    {
        // Act
        string result = Format<SomeNumericClass>(a => 32 > a.UShortNumber);

        // Assert
        result.Should().Be("(32 > a.UShortNumber)");
    }
#pragma warning restore SA1131

    [Fact]
    public void When_predicate_contains_an_explicit_narrowing_cast_then_convert_should_be_kept()
    {
        // Act
        string result = Format<SomeNumericClass>(a => (byte)a.Number == 42);

        // Assert
        result.Should().Be("(Convert(a.Number, Byte) == 42)");
    }

    [Fact]
    public void When_predicate_contains_an_explicit_cast_from_double_then_convert_should_be_kept()
    {
        // Act
        string result = Format<SomeNumericClass>(a => (int)a.DoubleNumber == 42);

        // Assert
        result.Should().Be("(Convert(a.DoubleNumber, Int32) == 42)");
    }

    [Fact]
    public void Formatting_a_lifted_binary_operator()
    {
        // Arrange
        var subject = new ClassWithNullables { Number = 42 };

        // Act
        Action act = () => subject.Should().Match<ClassWithNullables>(e => e.Number > 43);

        // Assert
        act.Should().Throw<XunitException>()
            .WithMessage("*e.Number > *43*");
    }

    private string Format(Expression<Func<SomeClass, bool>> expression) => Format<SomeClass>(expression);

    private string Format<T>(Expression<Func<T, bool>> expression)
    {
        var graph = new FormattedObjectGraph(maxLines: 100);

        formatter.Format(expression, graph, new FormattingContext(), null);

        return graph.ToString();
    }
}

internal class ClassWithNullables
{
    public int? Number { get; set; }
}

internal class SomeNumericClass
{
    public ushort UShortNumber { get; set; }

    public short ShortNumber { get; set; }

    public byte ByteNumber { get; set; }

    public int Number { get; set; }

    public double DoubleNumber { get; set; }
}

internal class SomeClass
{
    public string Text { get; set; }

    public int Number { get; set; }
}

internal static class SomeClassExtensions
{
    public static bool TextIsNotBlank(this SomeClass someObject) => !string.IsNullOrWhiteSpace(someObject.Text);
}
