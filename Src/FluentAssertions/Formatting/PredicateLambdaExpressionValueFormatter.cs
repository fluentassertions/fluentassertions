using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;

namespace FluentAssertions.Formatting;

/// <summary>
/// The <see cref="PredicateLambdaExpressionValueFormatter" /> is responsible for formatting
/// Boolean lambda expressions.
/// </summary>
public class PredicateLambdaExpressionValueFormatter : IValueFormatter
{
    public bool CanHandle(object value) => value is LambdaExpression;

    public void Format(object value, FormattedObjectGraph formattedGraph, FormattingContext context, FormatChild formatChild)
    {
        var lambdaExpression = (LambdaExpression)value;

        var reducedExpression = ReduceConstantSubExpressions(lambdaExpression.Body);

        reducedExpression = RemoveRedundantConverts(reducedExpression);

        if (reducedExpression is BinaryExpression { NodeType: ExpressionType.AndAlso } binaryExpression)
        {
            var subExpressions = ExtractChainOfExpressionsJoinedWithAndOperator(binaryExpression);
            formattedGraph.AddFragment(string.Join(" AndAlso ", subExpressions.Select(e => e.ToString())));
        }
        else
        {
            formattedGraph.AddFragment(reducedExpression.ToString());
        }
    }

    /// <summary>
    /// This step simplifies the lambda expression by replacing parts of it which do not depend on the lambda parameters
    /// with the actual values of these sub-expressions. The simplified expression is much easier to read.
    /// E.g. "(_.Text == "two") AndAlso (_.Number == 3)"
    /// Instead of "(_.Text == value(FluentAssertions.Specs.Collections.GenericCollectionAssertionsSpecs+c__DisplayClass122_0).twoText) AndAlso (_.Number == 3)".
    /// </summary>
    [StackTraceHidden]
    private static Expression ReduceConstantSubExpressions(Expression expression)
    {
        try
        {
            return new ConstantSubExpressionReductionVisitor().Visit(expression);
        }
        catch (Exception e) when (e is InvalidOperationException or NotSupportedException)
        {
            // Fallback if we make an invalid rewrite of the expression.
            return expression;
        }
    }

    /// <summary>
    /// This step removes redundant conversions that the C# compiler inserts when it widens a
    /// smaller integral type for a comparison, e.g. <c>Convert(x.Number, Int32)</c> for a
    /// <c>ushort</c> property in <c>x.Number &lt; 32</c>. The conversion does not change the
    /// value, so displaying it only makes the failure message harder to read.
    /// A conversion is only removed when the other operand of the comparison is a constant
    /// that fits in the narrower type, so the rewritten comparison stays a valid expression
    /// tree (e.g. <c>(a.UShortNumber &lt; 32)</c>). The rewritten tree is only used for
    /// display and is never compiled or executed. Narrowing conversions, conversions from
    /// floating-point types and user-defined conversions (which carry meaning) are kept.
    /// </summary>
    [StackTraceHidden]
    private static Expression RemoveRedundantConverts(Expression expression)
    {
        try
        {
            return new RedundantConvertRemovalVisitor().Visit(expression);
        }
        catch (Exception e) when (e is InvalidOperationException or NotSupportedException)
        {
            // Fallback if we make an invalid rewrite of the expression.
            return expression;
        }
    }

    /// <summary>
    /// This step simplifies the lambda expression by removing unnecessary parentheses for root level chain of AND operators.
    /// E.g. (_.Text == "two") AndAlso (_.Number == 3) AndAlso (_.OtherText == "foo")
    /// Instead of ((_.Text == "two") AndAlso (_.Number == 3)) AndAlso (_.OtherText == "foo")
    /// This simplification is only implemented for the chain of AND operators because this is the most common predicate scenario.
    /// Similar logic can be implemented in the future for other operators.
    /// </summary>
    [StackTraceHidden]
    private static List<Expression> ExtractChainOfExpressionsJoinedWithAndOperator(BinaryExpression binaryExpression)
    {
        var visitor = new AndOperatorChainExtractor();
        visitor.Visit(binaryExpression);
        return visitor.AndChain;
    }

    /// <summary>
    /// Expression visitor which removes redundant <see cref="ExpressionType.Convert"/> and
    /// <see cref="ExpressionType.ConvertChecked"/> nodes that widen an integral value without
    /// changing it, e.g. the <c>Convert(x.Number, Int32)</c> the compiler inserts when a
    /// <c>ushort</c> property is compared to an <c>int</c> constant. The conversion is removed
    /// from a comparison only when the other operand is a constant that fits in the narrower
    /// type, so the rewritten comparison (e.g. <c>a.UShortNumber &lt; 32</c>) stays valid:
    /// simply dropping the conversion would leave a binary operator over mismatched types
    /// that cannot be rebuilt.
    /// </summary>
    private sealed class RedundantConvertRemovalVisitor : ExpressionVisitor
    {
        protected override Expression VisitBinary(BinaryExpression node)
        {
            Expression left = Visit(node.Left);
            Expression right = Visit(node.Right);

            if (!node.IsLifted && TryStripWideningConvert(left, right, out Expression newLeft, out Expression newRight))
            {
                try
                {
                    return RebuildBinary(node, newLeft, newRight);
                }
                catch (Exception e) when (e is InvalidOperationException or NotSupportedException)
                {
                    // Fall through and keep the original operands.
                }
            }

            return RebuildBinary(node, left, right);
        }

        private static BinaryExpression RebuildBinary(BinaryExpression node, Expression left, Expression right)
        {
            return node.Conversion is null
                ? Expression.MakeBinary(node.NodeType, left, right, node.IsLifted, node.Method)
                : Expression.MakeBinary(node.NodeType, left, right, node.IsLifted, node.Method, node.Conversion);
        }

        private static bool TryStripWideningConvert(Expression left, Expression right, out Expression newLeft, out Expression newRight)
        {
            newLeft = left;
            newRight = right;

            if (TryStripOneSide(left, right, out newLeft, out newRight)
                || TryStripOneSide(right, left, out newRight, out newLeft))
            {
                return true;
            }

            return false;
        }

        private static bool TryStripOneSide(
            Expression convertSide, Expression constantSide, out Expression newConvertSide, out Expression newConstantSide)
        {
            newConvertSide = convertSide;
            newConstantSide = constantSide;

            if (!TryGetPlainConvert(convertSide, out UnaryExpression convert))
            {
                return false;
            }

            if (constantSide is not ConstantExpression constant || constant.Type != convert.Type)
            {
                return false;
            }

            if (!IsLosslessWideningIntegralConvert(convert.Operand.Type, convert.Type))
            {
                return false;
            }

            if (!TryConvertConstant(constant.Value, convert.Operand.Type, out object convertedValue))
            {
                return false;
            }

            newConvertSide = convert.Operand;
            newConstantSide = Expression.Constant(convertedValue, convert.Operand.Type);
            return true;
        }

        private static bool TryGetPlainConvert(Expression expression, out UnaryExpression convert)
        {
            convert = expression as UnaryExpression;

            return convert is not null
                && convert.NodeType is ExpressionType.Convert or ExpressionType.ConvertChecked
                && convert.Method is null;
        }

        private static bool TryConvertConstant(object value, Type targetType, out object convertedValue)
        {
            convertedValue = null;

            if (value is null)
            {
                return false;
            }

            try
            {
                convertedValue = Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
                return true;
            }
            catch (Exception e) when (e is InvalidCastException or FormatException or OverflowException)
            {
                // The constant does not fit in the narrower type; keep the conversion.
                return false;
            }
        }

        private static bool IsLosslessWideningIntegralConvert(Type sourceType, Type targetType)
        {
            if (sourceType == targetType)
            {
                return true;
            }

            if (!TryGetIntegralRank(sourceType, out bool sourceIsSigned, out int sourceBits)
                || !TryGetIntegralRank(targetType, out bool targetIsSigned, out int targetBits))
            {
                return false;
            }

            // A signed value never fits in an unsigned type; an unsigned value fits in a
            // signed type only when the target has strictly more bits.
            return sourceIsSigned switch
            {
                true when targetIsSigned => targetBits >= sourceBits,
                false when targetIsSigned => targetBits > sourceBits,
                false => targetBits >= sourceBits,
                _ => false,
            };
        }

        private static bool TryGetIntegralRank(Type type, out bool isSigned, out int bits)
        {
            (isSigned, bits) = Type.GetTypeCode(type) switch
            {
                TypeCode.SByte => (true, 8),
                TypeCode.Byte => (false, 8),
                TypeCode.Int16 => (true, 16),
                TypeCode.UInt16 => (false, 16),
                TypeCode.Int32 => (true, 32),
                TypeCode.UInt32 => (false, 32),
                TypeCode.Int64 => (true, 64),
                TypeCode.UInt64 => (false, 64),
                _ => (false, 0),
            };

            return bits != 0;
        }
    }

    /// <summary>
    /// Expression visitor which can detect whether the expression depends on parameters.
    /// </summary>
    private sealed class ParameterDetector : ExpressionVisitor
    {
        public bool HasParameters { get; private set; }

        public override Expression Visit(Expression node)
        {
            // As soon as at least one parameter was found in the expression tree we should stop iterating (this is achieved by not calling base.Visit).
            return HasParameters ? node : base.Visit(node);
        }

        protected override Expression VisitParameter(ParameterExpression node)
        {
            HasParameters = true;
            return node;
        }
    }

    /// <summary>
    /// Expression visitor which can replace constant sub-expressions with constant values.
    /// </summary>
    private sealed class ConstantSubExpressionReductionVisitor : ExpressionVisitor
    {
        public override Expression Visit(Expression node)
        {
            if (node is null)
            {
                return null;
            }

            if (node is ConstantExpression)
            {
                return node;
            }

            if (!HasLiftedOperator(node) && ExpressionIsConstant(node))
            {
                return Expression.Constant(Expression.Lambda(node).Compile().DynamicInvoke());
            }

            return base.Visit(node);
        }

        private static bool HasLiftedOperator(Expression expression) =>
            expression is BinaryExpression { IsLifted: true } or UnaryExpression { IsLifted: true };

        private static bool ExpressionIsConstant(Expression expression)
        {
            if (expression is NewExpression or MemberInitExpression)
            {
                return false;
            }

            var visitor = new ParameterDetector();
            visitor.Visit(expression);
            return !visitor.HasParameters;
        }
    }

    /// <summary>
    /// Expression visitor which can extract sub-expressions from an expression which has the following form:
    /// (SubExpression1) AND (SubExpression2) ... AND (SubExpressionN)
    /// </summary>
    private sealed class AndOperatorChainExtractor : ExpressionVisitor
    {
        public List<Expression> AndChain { get; } = [];

        public override Expression Visit(Expression node)
        {
            if (node!.NodeType == ExpressionType.AndAlso)
            {
                var binaryExpression = (BinaryExpression)node;
                Visit(binaryExpression.Left);
                Visit(binaryExpression.Right);
            }
            else
            {
                AndChain.Add(node);
            }

            return null;
        }
    }
}
