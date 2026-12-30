using System;
using Microsoft.CodeAnalysis;

namespace ViewModelPlus.ParsedEntities
{
    internal sealed record ClassModelValidator
    {
        private ClassModelValidator() { }

        public string FullClassName { get; set; } = "";

        public string MethodName { get; set; } = "";

        public string ReturnType { get; set; } = "";

        public ModelValidatorAttribute Attribute { get; set; } = null!;

        public static ClassModelValidator Create(IMethodSymbol method, ModelValidatorAttribute attribute)
        {
            if (method is null)
                throw new ArgumentNullException(nameof(method));
            if (attribute is null)
                throw new ArgumentNullException(nameof(attribute));

            return new ClassModelValidator
            {
                FullClassName = method.ContainingType.ToDisplayString(),
                MethodName = method.Name,
                ReturnType = method.ReturnType.ToDisplayString(),
                Attribute = attribute
            };
        }
    }
}