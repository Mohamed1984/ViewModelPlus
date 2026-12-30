using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ViewModelPlus.ParsedEntities
{
    internal sealed record AttributeDescriptor
    {
        private AttributeDescriptor(
            string className,
            EquatableArray<string> constructorArguments,
            EquatableSet<AttributePropertyValue> properties)
        {
            ClassName = className;
            ConstructorArguments = constructorArguments;
            Properties = properties;
        }

        public string ClassName { get; }

        public EquatableArray<string> ConstructorArguments { get; }

        public EquatableSet<AttributePropertyValue> Properties { get; }

        public static AttributeDescriptor Create(AttributeData attributeData)
        {
            if (attributeData is null)
                throw new ArgumentNullException(nameof(attributeData));

            var constructorArguments = EquatableArray<string>.Empty;
            if (attributeData.ConstructorArguments.Length > 0)
            {
                var args = new List<string>(attributeData.ConstructorArguments.Length);
                foreach (var ca in attributeData.ConstructorArguments)
                {
                    args.Add(FormatTypedConstant(ca));
                }
                constructorArguments = args.ToEquatableArray();
            }

            var properties = EquatableSet<AttributePropertyValue>.Empty;
            if (attributeData.NamedArguments.Length > 0)
            {
                var props = new List<AttributePropertyValue>(attributeData.NamedArguments.Length);
                foreach (var pv in attributeData.NamedArguments)
                {
                    props.Add(new AttributePropertyValue(pv.Key, FormatTypedConstant(pv.Value)));
                }
                properties = props.ToEquatableSet();
            }

            return new AttributeDescriptor(
                attributeData.AttributeClass?.ToDisplayString() ?? "",
                constructorArguments,
                properties);
        }

        private static string FormatTypedConstant(TypedConstant constant)
        {
            if (constant.Kind == TypedConstantKind.Error)
                return "default";

            if (constant.IsNull)
                return "null";

            if (constant.Kind == TypedConstantKind.Array)
            {
                var elementType = constant.Type is IArrayTypeSymbol arrayType
                    ? arrayType.ElementType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                    : "object";
                var values = string.Join(", ", constant.Values.Select(FormatTypedConstant));
                return $"new {elementType}[] {{ {values} }}";
            }

            return constant.ToCSharpString();
        }
    }

    internal sealed record AttributePropertyValue
    {
        public AttributePropertyValue(string name, string value)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Value = value ?? throw new ArgumentNullException(nameof(value));
        }

        public string Name { get; }

        public string Value { get; }
    }
}