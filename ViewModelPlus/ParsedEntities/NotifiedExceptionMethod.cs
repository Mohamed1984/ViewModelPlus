using Microsoft.CodeAnalysis;

namespace ViewModelPlus.ParsedEntities
{
    internal sealed record NotifiedExceptionMethod
    {
        private NotifiedExceptionMethod() { }

        public string FullClassName { get; set; } = "";

        public string MethodName { get; set; } = "";

        public NotifyExceptionsAttribute Attribute { get; set; } = new();

        public SynchronousMethodDescriptor SynchronousMethodDescriptor { get; set; } = new();

        public static NotifiedExceptionMethod Create(IMethodSymbol method, NotifyExceptionsAttribute attribute)
        {
            var descriptor = new SynchronousMethodDescriptor
            {
                ReturnsVoid = method.ReturnsVoid,
                ReturnTypeName = method.ReturnType.ToDisplayString(),
                OriginalMethodName = method.Name,
                ModifiedMethodName = GeneratorUtils.CapitalizeFirstLetter(method.Name, out _)
            };

            if (method.TypeParameters.Length > 0)
            {
                descriptor.GenericTypeParameterList = "<" + string.Join(",", method.TypeParameters.Select(parameter => parameter.Name)) + ">";
                descriptor.GenericConstraintClauses = GetGenericConstraintClauses(method.TypeParameters);
            }

            var parameterDeclarations = new string[method.Parameters.Length];
            var parameterNames = new string[method.Parameters.Length];
            var outParameterInitializers = new List<string>();

            for (var i = 0; i < method.Parameters.Length; i++)
            {
                var parameter = method.Parameters[i];
                parameterDeclarations[i] = parameter.ToDisplayString();
                if (parameter.RefKind == RefKind.Out)
                    outParameterInitializers.Add($"{parameter.Name} = default!;");
                parameterNames[i] = parameter.RefKind switch
                {
                    RefKind.Ref => $"ref {parameter.Name}",
                    RefKind.Out => $"out {parameter.Name}",
                    RefKind.In => $"in {parameter.Name}",
                    _ => parameter.Name
                };
            }

            descriptor.ParameterListDeclaration = string.Join(",", parameterDeclarations);
            descriptor.ParameterList = string.Join(",", parameterNames);
            descriptor.OutParameterInitializers = string.Join("\n", outParameterInitializers);

            return new NotifiedExceptionMethod
            {
                FullClassName = method.ContainingType.ToDisplayString(),
                MethodName = method.Name,
                Attribute = attribute,
                SynchronousMethodDescriptor = descriptor
            };
        }

        private static string GetGenericConstraintClauses(System.Collections.Immutable.ImmutableArray<ITypeParameterSymbol> parameters)
        {
            var clauses = new List<string>();

            foreach (var parameter in parameters)
            {
                var constraints = new List<string>();
                if (parameter.HasUnmanagedTypeConstraint)
                    constraints.Add("unmanaged");
                else if (parameter.HasValueTypeConstraint)
                    constraints.Add("struct");
                else if (parameter.HasReferenceTypeConstraint)
                    constraints.Add(parameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated ? "class?" : "class");
                else if (parameter.HasNotNullConstraint)
                    constraints.Add("notnull");

                constraints.AddRange(parameter.ConstraintTypes.Select(type => type.ToDisplayString()));
                if (parameter.HasConstructorConstraint)
                    constraints.Add("new()");

                if (constraints.Count > 0)
                    clauses.Add($"where {parameter.Name} : {string.Join(", ", constraints)}");
            }

            return string.Join("\n", clauses);
        }
    }
}
