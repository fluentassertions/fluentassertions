using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Xunit;
using Xunit.Sdk;

namespace Intellenum
{
    /// <summary>
    /// Mimics the attribute users put on their own type
    /// (<c>[Intellenum] public partial class State { ... }</c>).
    /// Lives in the same namespace as the real attribute,
    /// <c>Intellenum.IntellenumAttribute</c>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    internal sealed class IntellenumAttribute : Attribute
    {
    }
}

namespace FluentAssertions.Equivalency.Specs
{
    /// <summary>
    /// Specs for https://github.com/fluentassertions/fluentassertions/issues/3162
    /// ("Intellenum enums are not properly detected").
    ///
    /// <see cref="IntellenumState"/> below is a faithful hand-written copy of the code
    /// Intellenum (https://github.com/SteveDunn/Intellenum) generates for
    /// <code>
    /// [Intellenum]
    /// public partial class State
    /// {
    ///     public static readonly State Alabama, Alaska;
    /// }
    /// </code>
    /// The test project cannot reference the real Intellenum package, so the
    /// generated shape (Value/Name properties, Equals/GetHashCode, operators,
    /// IComparable{T}, ToString, List/FromValue) is reproduced by hand.
    /// </summary>
    public class IntellenumSpecs
    {
        [Fact]
        public void When_the_same_intellenum_member_is_equivalent_it_should_succeed()
        {
            // Arrange
            object subject = IntellenumState.Alabama;
            object expectation = IntellenumState.Alabama;

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().NotThrow();
        }

        [Fact]
        public void When_intellenum_members_with_the_same_value_are_compared_it_should_succeed()
        {
            // Arrange: a value-constructed instance has the placeholder name
            // "[INFERRED-TO-BE-REPLACED!]", while the canonical member is named
            // "Alabama". The two are equal by value.
            var subject = new { State = new IntellenumState(1) };
            var expectation = new { State = IntellenumState.Alabama };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().NotThrow();
        }

        [Fact]
        public void When_intellenum_members_with_different_values_are_compared_it_should_fail()
        {
            // Arrange
            var subject = new { State = new IntellenumState(1) };
            var expectation = new { State = IntellenumState.Alaska };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>()
                .WithMessage("Expected*to equal IntellenumState.Alaska {value: 2} by value*but found IntellenumState.[INFERRED-TO-BE-REPLACED!] {value: 1}*");
        }

        [Fact]
        public void When_the_actual_intellenum_value_is_null_it_should_report_that_properly()
        {
            // Arrange
            var subject = new { State = (IntellenumState)null };
            var expectation = new { State = IntellenumState.Alabama };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>()
                .WithMessage("Expected*IntellenumState.Alabama {value: 1}*but found*<null>*");
        }

        [Fact]
        public void When_asserting_members_from_different_intellenum_types_are_equivalent_it_should_compare_by_value_by_default()
        {
            // Arrange
            var subject = new { State = IntellenumState.Alabama };
            var expectation = new { State = IntellenumRegion.North };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().NotThrow();
        }

        [Fact]
        public void When_asserting_members_from_different_intellenum_types_are_equivalent_it_should_compare_by_name_when_configured()
        {
            // Arrange
            var subject = new { State = IntellenumState.Alabama };
            var expectation = new { State = IntellenumRegion.South };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation, o => o.ComparingEnumsByName());

            // Assert
            act.Should().Throw<XunitException>()
                .WithMessage("Expected*to equal*by name*");
        }

        [Fact]
        public void When_intellenum_members_with_the_same_value_but_different_names_are_compared_by_name_it_should_fail()
        {
            // Arrange
            var subject = new { State = new IntellenumState(1) };
            var expectation = new { State = IntellenumState.Alabama };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation, o => o.ComparingEnumsByName());

            // Assert
            act.Should().Throw<XunitException>();
        }

        [Fact]
        public void When_intellenum_members_with_the_same_name_are_compared_by_name_it_should_succeed()
        {
            // Arrange
            var subject = new { State = IntellenumState.Alabama };
            var expectation = new { State = IntellenumState.Alabama };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation, o => o.ComparingEnumsByName());

            // Assert
            act.Should().NotThrow();
        }

        [Fact]
        public void When_intellenum_members_with_different_values_are_compared_by_name_it_should_fail()
        {
            // Arrange
            var subject = new { State = IntellenumState.Alabama };
            var expectation = new { State = IntellenumState.Alaska };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation, o => o.ComparingEnumsByName());

            // Assert
            act.Should().Throw<XunitException>()
                .WithMessage("Expected*to equal*by name*");
        }

        [Fact]
        public void When_collections_of_intellenums_with_the_same_values_are_compared_it_should_succeed()
        {
            // Arrange
            IntellenumState[] subject = [new IntellenumState(1), IntellenumState.Alaska];
            IntellenumState[] expectation = [IntellenumState.Alabama, new IntellenumState(2)];

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().NotThrow();
        }
    }

    /// <summary>
    /// Hand-written copy of the code Intellenum generates for an
    /// <c>int</c>-based "smart enum" with members Alabama (1) and Alaska (2).
    /// See https://github.com/SteveDunn/Intellenum (src/Intellenum/Generators/ClassGenerator.cs).
    /// </summary>
    [ExcludeFromCodeCoverage]
    [System.CodeDom.Compiler.GeneratedCode("Intellenum", "1.0.0.0")]
    [Intellenum.Intellenum]
    public sealed class IntellenumState : IEquatable<IntellenumState>, IComparable, IComparable<IntellenumState>
    {
        public static readonly IntellenumState Alabama = new("Alabama", 1);
        public static readonly IntellenumState Alaska = new("Alaska", 2);

        private readonly bool _isInitialized;
        private readonly int _value;
        private readonly string _name;

        public int Value => _value;

        public IntellenumState()
        {
            _isInitialized = false;
            _value = default;
            _name = "[UNDEFINED]";
        }

        public IntellenumState(int value)
        {
            _value = value;
            _name = "[INFERRED-TO-BE-REPLACED!]";
            _isInitialized = true;
        }

        private IntellenumState(string name, int value)
        {
            _value = value;
            _name = name;
            _isInitialized = true;
        }

        public string Name => _name;

        public void Deconstruct(out string Name, out int Value)
        {
            Name = _name;
            Value = _value;
        }

        public static IntellenumState FromValue(int value)
        {
            return value switch
            {
                1 => Alabama,
                2 => Alaska,
                _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown value")
            };
        }

        public static IEnumerable<IntellenumState> List()
        {
            yield return Alabama;
            yield return Alaska;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(IntellenumState other)
        {
            if (ReferenceEquals(null, other))
            {
                return false;
            }

            // It's possible to create uninitialized members via converters such as EfCore (HasDefaultValue), which call Equals.
            // We treat anything uninitialized as not equal to anything, even other uninitialized members of this type.
            if (!_isInitialized || !other._isInitialized)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return GetType() == other.GetType() && EqualityComparer<int>.Default.Equals(Value, other.Value);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj)
        {
            if (ReferenceEquals(null, obj))
            {
                return false;
            }

            if (ReferenceEquals(this, obj))
            {
                return true;
            }

            if (obj.GetType() != GetType())
            {
                return false;
            }

            return Equals((IntellenumState)obj);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(IntellenumState left, IntellenumState right) => Equals(left, right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(IntellenumState left, IntellenumState right) => !Equals(left, right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(IntellenumState left, int right) => Equals(left.Value, right);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(IntellenumState left, int right) => !Equals(left.Value, right);

        public int CompareTo(IntellenumState other) => Value.CompareTo(other?.Value);

        public int CompareTo(object obj) => obj is IntellenumState other ? CompareTo(other) : 1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => GetType().GetHashCode() ^ _value.GetHashCode();

        public override string ToString() => _name;
    }

    /// <summary>
    /// A second, minimal Intellenum shape (members North (1) and South (2)) used to verify
    /// that members of different Intellenum types are compared like members of different
    /// real enums: by value by default, by name when configured.
    /// </summary>
    [ExcludeFromCodeCoverage]
    [System.CodeDom.Compiler.GeneratedCode("Intellenum", "1.0.0.0")]
    [Intellenum.Intellenum]
    public sealed class IntellenumRegion : IEquatable<IntellenumRegion>
    {
        public static readonly IntellenumRegion North = new("North", 1);
        public static readonly IntellenumRegion South = new("South", 2);

        private readonly int _value;
        private readonly string _name;

        public int Value => _value;

        public string Name => _name;

        private IntellenumRegion(string name, int value)
        {
            _value = value;
            _name = name;
        }

        public bool Equals(IntellenumRegion other)
        {
            return other is not null && GetType() == other.GetType() && Value == other.Value;
        }

        public override bool Equals(object obj)
        {
            return obj is IntellenumRegion other && Equals(other);
        }

        public override int GetHashCode() => GetType().GetHashCode() ^ _value.GetHashCode();

        public override string ToString() => _name;
    }
}
