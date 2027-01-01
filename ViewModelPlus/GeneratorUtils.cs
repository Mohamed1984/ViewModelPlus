using System;
using System.Linq;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.ComponentModel;
using System.Collections.Immutable;
using System.Diagnostics;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Reflection.Metadata;
using System.Security.Cryptography;
using ViewModelPlus.ParsedEntities;

namespace ViewModelPlus
{
    internal static class GeneratorUtils
    {
        public const string HandleExceptionMethodName = "HandleException";
        public const string GlobalsClassName = "ViewModelPlusGlobals";

        public static string[] GetAllReferencedNamespaces(this INamedTypeSymbol classSymbol)
        {
            var refNamespaces = new HashSet<string>();

            var members = classSymbol.GetMembers();
            foreach (var m in members)
            {
                string? ns;
                if (m.Kind == SymbolKind.Property && m is IPropertySymbol prop)
                {
                    if (prop.Type.IsReferenceType == false)
                        continue;
                    ns = prop.Type.ContainingNamespace?.ToDisplayString();
                    if (!string.IsNullOrEmpty(ns))
                        refNamespaces.Add(ns);
                }
                else if (m.Kind == SymbolKind.Field && m is IFieldSymbol f)
                {
                    if (f.Type.IsReferenceType == false)
                        continue;
                    ns = f.Type.ContainingNamespace?.ToDisplayString();
                    if (!string.IsNullOrEmpty(ns))
                        refNamespaces.Add(ns);
                }
                else if (m.Kind == SymbolKind.Method && m is IMethodSymbol method)
                {
                    if (!method.ReturnsVoid)
                    {
                        if (method.ReturnType.IsReferenceType == false)
                            continue;
                        ns = method.ReturnType.ContainingNamespace?.ToDisplayString();
                        if (!string.IsNullOrEmpty(ns))
                            refNamespaces.Add(ns);
                    }
                    foreach (var param in method.Parameters)
                    {
                        if (param.Type.IsReferenceType == false)
                            continue;
                        ns = param.Type.ContainingNamespace?.ToDisplayString();
                        if (!string.IsNullOrEmpty(ns))
                            refNamespaces.Add(ns);
                    }
                }
            }
            return refNamespaces.ToArray();
        }

        public static string GetNamespaceDisplayString(this INamedTypeSymbol typeSymbol)
        {
            return typeSymbol.ContainingNamespace is null || typeSymbol.ContainingNamespace.IsGlobalNamespace
                ? ""
                : typeSymbol.ContainingNamespace.ToDisplayString();
        }

        public static bool IsGlobalsClass(this INamedTypeSymbol typeSymbol)
        {
            return typeSymbol.TypeKind == TypeKind.Class
                && typeSymbol.ContainingType is null
                && typeSymbol.Name == GlobalsClassName;
        }

        public static bool IsFileLocalClass(this INamedTypeSymbol typeSymbol)
        {
            foreach (var syntaxRef in typeSymbol.DeclaringSyntaxReferences)
            {
                if (syntaxRef.GetSyntax() is ClassDeclarationSyntax cds)
                {
                    foreach (var mod in cds.Modifiers)
                    {
                        if (mod.ValueText == "file")
                            return true;
                    }
                }
            }
            return false;
        }

        private static bool IsAccessibleInSameAssembly(Accessibility accessibility)
        {
            return accessibility == Accessibility.Public
                || accessibility == Accessibility.Internal
                || accessibility == Accessibility.ProtectedOrInternal;
        }

        public static bool TryGetExceptionInheritanceDepth(ITypeSymbol type, out int depth)
        {
            depth = 0;
            var current = type as INamedTypeSymbol;
            while (current is not null)
            {
                if (current.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) == "global::System.Exception")
                    return true;
                current = current.BaseType;
                depth++;
            }
            depth = -1;
            return false;
        }

        public static bool TryClassifyHandleExceptionMethod(
            IMethodSymbol method,
            out string exceptionTypeFullName,
            out int inheritanceDepth,
            out bool hasOutMessage,
            out string? errorDetail)
        {
            exceptionTypeFullName = "";
            inheritanceDepth = -1;
            hasOutMessage = false;
            errorDetail = null;

            if (method.IsGenericMethod)
            {
                errorDetail = $"The method {method.Name} cannot be generic";
                return false;
            }

            if (!method.ReturnsVoid)
            {
                errorDetail = $"The method {method.Name} must return void";
                return false;
            }

            if (method.Parameters.Length != 1 && method.Parameters.Length != 2)
            {
                errorDetail = $"The method {method.Name} must take either (TException ex) or (TException ex, out string message)";
                return false;
            }

            var exParam = method.Parameters[0];
            if (exParam.RefKind != RefKind.None || !TryGetExceptionInheritanceDepth(exParam.Type, out inheritanceDepth))
            {
                errorDetail = $"The first parameter of {method.Name} must be System.Exception or a type derived from System.Exception";
                return false;
            }

            if (method.Parameters.Length == 2)
            {
                var msgParam = method.Parameters[1];
                if (msgParam.RefKind != RefKind.Out
                    || msgParam.Type.SpecialType != SpecialType.System_String
                    || msgParam.Type.NullableAnnotation == NullableAnnotation.Annotated)
                {
                    errorDetail = $"The second parameter of {method.Name} must be a non-nullable 'out string'";
                    return false;
                }
                hasOutMessage = true;
            }

            exceptionTypeFullName = exParam.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            return true;
        }

        public static ExceptionHandlerDescriptor? ParseExceptionHandler(IMethodSymbol method)
        {
            if (method.Name != HandleExceptionMethodName)
                return null;

            var containingType = method.ContainingType;
            if (containingType is null)
                return null;

            bool isViewModel = containingType.HasAttribute(nameof(ExtendViewModelAttribute));
            bool isGlobals = !isViewModel && containingType.IsGlobalsClass();

            if (!isViewModel && !isGlobals)
                return null;

            if (isGlobals)
            {
                if (!containingType.IsStatic || containingType.IsFileLocalClass())
                    return null;

                if (!IsAccessibleInSameAssembly(containingType.DeclaredAccessibility))
                    return null;

                if (!IsAccessibleInSameAssembly(method.DeclaredAccessibility))
                    return null;
            }

            if (!TryClassifyHandleExceptionMethod(method, out var exFullName, out var depth, out var hasOutMessage, out _))
                return null;

            var ns = containingType.GetNamespaceDisplayString();
            var globalsFullName = isGlobals
                ? containingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
                : "";

            return new ExceptionHandlerDescriptor
            {
                OwnerFullClassName = containingType.ToDisplayString(),
                NamespaceName = ns,
                ExceptionTypeFullName = exFullName,
                InheritanceDepth = depth,
                HasOutMessage = hasOutMessage,
                IsFromGlobals = isGlobals,
                GlobalsClassFullName = globalsFullName
            };
        }

        public static IEnumerable<ExceptionHandlerDescriptor> GetExternalGlobalsExceptionHandlers(
            Compilation compilation,
            INamedTypeSymbol viewModelClass)
        {
            var ns = viewModelClass.GetNamespaceDisplayString();
            var metadataName = string.IsNullOrEmpty(ns) ? GlobalsClassName : ns + "." + GlobalsClassName;
            var globalsType = compilation.GetTypeByMetadataName(metadataName);

            if (globalsType is null
                || SymbolEqualityComparer.Default.Equals(globalsType.ContainingAssembly, compilation.Assembly)
                || !globalsType.IsStatic
                || !compilation.IsSymbolAccessibleWithin(globalsType, viewModelClass))
            {
                return Array.Empty<ExceptionHandlerDescriptor>();
            }

            var results = new List<ExceptionHandlerDescriptor>();
            var globalsFullName = globalsType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

            foreach (var member in globalsType.GetMembers(HandleExceptionMethodName))
            {
                if (member is not IMethodSymbol method || !method.IsStatic)
                    continue;

                if (!compilation.IsSymbolAccessibleWithin(method, viewModelClass))
                    continue;

                if (!TryClassifyHandleExceptionMethod(method, out var exFullName, out var depth, out var hasOutMessage, out _))
                    continue;

                results.Add(new ExceptionHandlerDescriptor
                {
                    OwnerFullClassName = globalsType.ToDisplayString(),
                    NamespaceName = ns,
                    ExceptionTypeFullName = exFullName,
                    InheritanceDepth = depth,
                    HasOutMessage = hasOutMessage,
                    IsFromGlobals = true,
                    GlobalsClassFullName = globalsFullName
                });
            }

            return results;
        }

        public static void CheckExceptionHandlerMethod(this IMethodSymbol method, DiagnosticCollector dc)
        {
            if (method.Name != HandleExceptionMethodName)
                return;

            var containingType = method.ContainingType;
            if (containingType is null)
                return;

            bool isViewModel = containingType.HasAttribute(nameof(ExtendViewModelAttribute));
            bool isGlobals = !isViewModel && containingType.IsGlobalsClass();

            if (!isViewModel && !isGlobals)
                return;

            if (isGlobals && !containingType.IsStatic)
                return;

            var loc = method.Locations.FirstOrDefault() ?? Location.None;
            dc.SetCurrentLocation(loc);

            if (isGlobals && !IsAccessibleInSameAssembly(method.DeclaredAccessibility))
            {
                var ddesc = new DiagnosticDescriptor("VM025", "Inaccessible HandleException method",
                    $"{GlobalsClassName}.{HandleExceptionMethodName} must be public or internal so generated ViewModel code can call it",
                    "ViewModelPlus", DiagnosticSeverity.Error, true);
                dc.Add(ddesc);
            }

            if (!TryClassifyHandleExceptionMethod(method, out var exFullName, out _, out _, out var errorDetail))
            {
                var ddesc = new DiagnosticDescriptor("VM023", "Invalid HandleException signature",
                    errorDetail ?? $"Invalid {HandleExceptionMethodName} signature",
                    "ViewModelPlus", DiagnosticSeverity.Error, true);
                dc.Add(ddesc);
                return;
            }

            int sameExceptionCount = 0;
            foreach (var member in containingType.GetMembers(HandleExceptionMethodName))
            {
                if (member is not IMethodSymbol other)
                    continue;
                if (TryClassifyHandleExceptionMethod(other, out var otherExFullName, out _, out _, out _)
                    && otherExFullName == exFullName)
                {
                    sameExceptionCount++;
                }
            }

            if (sameExceptionCount > 1)
            {
                var ddesc = new DiagnosticDescriptor("VM024", "Duplicate HandleException handler",
                    $"Multiple {HandleExceptionMethodName} methods handle '{exFullName}' in '{containingType.Name}'. Define only one overload per exception type.",
                    "ViewModelPlus", DiagnosticSeverity.Error, true);
                dc.Add(ddesc);
            }
        }

        public static void CheckGlobalsClass(this INamedTypeSymbol classSymbol, ClassDeclarationSyntax syntax, DiagnosticCollector dc)
        {
            if (!classSymbol.IsGlobalsClass())
                return;

            if (classSymbol.DeclaringSyntaxReferences.Length > 0
                && classSymbol.DeclaringSyntaxReferences[0].GetSyntax() != syntax)
            {
                return;
            }

            dc.SetCurrentLocation(syntax.Identifier.GetLocation());

            if (!classSymbol.IsStatic)
            {
                var ddesc = new DiagnosticDescriptor("VM026", "ViewModelPlusGlobals is not static",
                    $"{GlobalsClassName} must be declared 'static' to be used for async task exception handling",
                    "ViewModelPlus", DiagnosticSeverity.Warning, true);
                dc.Add(ddesc);
            }

            if (classSymbol.IsFileLocalClass())
            {
                var ddesc = new DiagnosticDescriptor("VM025", "Inaccessible ViewModelPlusGlobals class",
                    $"{GlobalsClassName} cannot be file-local; declare it 'public static' or 'internal static'",
                    "ViewModelPlus", DiagnosticSeverity.Error, true);
                dc.Add(ddesc);
            }
        }

        //checks the annotated method has the correct conventions

        public static bool IsValidAsyncTask(this MethodDeclarationSyntax m)
        {
            bool isPrivate = false;
            bool isAsync = false;
            foreach (var modifier in m.Modifiers)
            {
                if ("private" == modifier.ToString())
                    isPrivate = true;
                if ("async" == modifier.ToString())
                    isAsync = true;
            }

            if (isPrivate == false)
                return false;

            if (!isAsync)
                return false;

            var returnTypeName = m.ReturnType.ToString();

            bool isTaskReturn =
                returnTypeName == "Task"
                || returnTypeName.StartsWith("Task<")
                || returnTypeName == "System.Threading.Tasks.Task"
                || returnTypeName.StartsWith("System.Threading.Tasks.Task<")
                || returnTypeName == "global::System.Threading.Tasks.Task"
                || returnTypeName.StartsWith("global::System.Threading.Tasks.Task<");

            if (!isTaskReturn)
                return false;

            CapitalizeFirstLetter(m.Identifier.ToString(), out var modified);
            if (modified == false)
                return false;

            return true;
        }

        public static bool IsValidNotifiedField(this FieldDeclarationSyntax f)
        {
            //only private fields that start with _ or small letters are accepted
            bool isPrivate = false;
            bool isProtected = false;

            foreach (var modifier in f.Modifiers)
            {
                if ("private" == modifier.ToString())
                    isPrivate = true;
                if ("protected" == modifier.ToString())
                    isProtected = true;
            }

            var fieldName = f.Declaration.Variables[0].Identifier.ToString();

            //must be private field
            if (isPrivate == false && isProtected == false)
                return false;

            //and with first letter small or underscore
            var PropertyName = CapitalizeFirstLetter(fieldName, out var modified);

            if (modified == false)
                return false;

            return true;
        }

        public static bool IsValidPropertyValidatorMethod(this MethodDeclarationSyntax m)
        {
            return m.ReturnType.ToString().Contains("bool")
                && m.ParameterList.Parameters.Count == 1;
        }

        public static bool IsValidModelValidatorMethod(this MethodDeclarationSyntax m)
        {
            if (!m.ReturnType.ToString().Contains("bool"))
                return false;
            if (m.ParameterList.Parameters.Count != 0)
                return false;
            return true;
        }

        internal static string CapitalizeFirstLetter(string fieldName, out bool modified)
        {
            var PropertyName = "";
            modified = false;

            var firstLetter = fieldName[0];
            if (firstLetter == '_')
            {
                modified = true;
                PropertyName = fieldName.Substring(1);
                var smallLetter = Char.ToUpper(PropertyName[0]);
                PropertyName = smallLetter + PropertyName.Substring(1);
            }
            else if (Char.IsLower(firstLetter))
            {
                modified = true;
                var smallLetter = Char.ToUpper(fieldName[0]);
                PropertyName = smallLetter + fieldName.Substring(1);
            }
            else
                PropertyName = fieldName;
            return PropertyName;
        }

        public static AttributeData[] GetAttribute(this ISymbol sym, string attrFullName)
        {
            var attrs = sym.GetAttributes();
            var result = new List<AttributeData>();
            foreach (var attr in attrs)
            {
                if (attr.AttributeClass?.ToDisplayString() == attrFullName)
                    result.Add(attr);
            }
            return result.ToArray();
        }

        public static AttributeData[] GetValidationAttributes(this ISymbol prop)
        {
            var attrs = prop.GetAttributes();
            var annotations = new HashSet<AttributeData>();
            foreach (var attr in attrs)
                if (attr.IsValidationAttribute())
                    annotations.Add(attr);
            return annotations.ToArray();
        }

        internal static bool IsValidationAttribute(this AttributeData attr)
        {
            if (attr.AttributeClass == null)
                return false;
            if (attr.AttributeClass.ContainingNamespace.ToDisplayString().Contains("System.ComponentModel.DataAnnotations") == false)
                return false;

            var baseClass = attr.AttributeClass.BaseType;

            while (baseClass != null)
            {
                if (baseClass.Name == "ValidationAttribute")
                    return true;
                baseClass = baseClass.BaseType;
            }
            return false;
        }

        static internal T? CreateFromAttributeData<T>(this AttributeData ad, DiagnosticCollector? diagnostics = null) where T : Attribute
        {
            var type = typeof(T);

            Debug.Assert(type.Name == ad.AttributeClass?.Name
                && type.Namespace == ad.AttributeClass?.ContainingNamespace.Name, "Invalid attribute class name or namespace name");

            if (ad.AttributeConstructor == null)
            {
                diagnostics?.Add(new DiagnosticDescriptor("VM009", "Attribute declaration error"
                            , $"Attribute {type.Name} cannot be constructed", "ViewModelPlus",
                            DiagnosticSeverity.Error, true));
                return null;
            }

            var constParams = ad.AttributeConstructor.Parameters;

            var typeConstructors = type.GetConstructors();

            System.Reflection.ConstructorInfo? cons = null;

            List<Type> paramTypes = new List<Type>();
            foreach (var con in typeConstructors)
            {
                bool constFound = true;

                var ps = con.GetParameters();

                paramTypes.Clear();

                if (ps.Length != constParams.Length)
                    constFound = false;
                else
                    for (int i = 0; i < constParams.Length; i++)
                    {
                        var p = ps[i];
                        var constParam = constParams[i];
                        paramTypes.Add(p.ParameterType);
                        if (p.Name != constParam.Name)
                        {
                            constFound = false;
                            break;
                        }

                    }
                if (constFound)
                {
                    cons = con;
                    break;
                }
            }

            if (cons == null)
            {
                diagnostics?.Add(new DiagnosticDescriptor("VM001", "No valid constructor", "Cannot find a suitable constructor for attribute " + type.Name, "ViewModelPlus", DiagnosticSeverity.Error, true));
                return null;
            }

            var constArgs = ad.ConstructorArguments;
            List<object?> args = new();

            int j = 0;
            for (int i = 0; i < constParams.Length; i++)
            {
                var constParam = constParams[i];

                object? constArg;

                if (i < constArgs.Length)
                {
                    if (constParams[i].Type.Kind != SymbolKind.ArrayType)
                    {
                        constArg = constArgs[j].Value;
                    }
                    else if (constParams[i].Type.Kind == SymbolKind.ArrayType
                        && constArgs[j].Kind == TypedConstantKind.Array)
                    {
                        var values = constArgs[j].Values;

                        var arrArg = Array.CreateInstance(
                            paramTypes[i].GetElementType(), values.Length);

                        for (int k = 0; k < values.Length; k++)
                        {
                            arrArg.SetValue(values[k].Value, k);
                        }

                        constArg = arrArg;
                    }
                    else if (constParam.Type.Kind == SymbolKind.ArrayType &&
                        constParam.IsParams)
                    {
                        List<object> paramArgs = new()
                        {
                            constArgs[j].Value
                        };
                        while (j + 1 < constArgs.Length && constArgs[j + 1].Type == constArgs[j].Type)
                        {
                            j = j + 1;
                            paramArgs.Add(constArgs[j].Value);
                        }
                        var typedParamArgs = Array.CreateInstance(paramArgs[0].GetType(), paramArgs.Count);

                        Array.Copy(paramArgs.ToArray(), typedParamArgs, paramArgs.Count);

                        constArg = typedParamArgs;
                    }
                    else
                    {
                        diagnostics?.Add(new DiagnosticDescriptor("VM005", "Attribute declaration error"
                            , $"Attribute {type.Name} parameter {constParam.Name} cannot be mapped", "ViewModelPlus",
                            DiagnosticSeverity.Error, true));
                        return null;
                    }
                }
                else if (constParam.IsParams)
                {
                    constArg = Array.CreateInstance(
                            paramTypes[i].GetElementType(), 0);
                }
                else if (constParam.HasExplicitDefaultValue)
                {
                    constArg = constParam.ExplicitDefaultValue;
                }
                else
                {
                    diagnostics?.Add(new DiagnosticDescriptor("VM002", $"The parameter {constParam.ToDisplayString()} is not supplied"
                            , $"Parameter {constParam.Name} is not supplied and has no default value", "ViewModelPlus",
                            DiagnosticSeverity.Error, true));
                    return null;
                }
                args.Add(constArg);
                j++;
            }

            T newAttr;
            try
            {
                newAttr = (T)cons.Invoke(args.ToArray());
            }
            catch (Exception)
            {
                diagnostics?.Add(new DiagnosticDescriptor("VM007", $"The attribute {ad.AttributeClass?.ToDisplayString()} cannot be constructed"
                            , $"The attribute {ad.AttributeClass?.ToDisplayString()} Cannot be constructed using the supplied arguments", "ViewModelPlus",
                            DiagnosticSeverity.Error, true));
                return null;
            }

            var propDic = ad.NamedArguments.ToImmutableSortedDictionary();

            var props = type.GetProperties();
            foreach (var prop in props)
            {
                if (propDic.ContainsKey(prop.Name) == false)
                    continue;

                var propVal = propDic[prop.Name];
                if (propVal.Kind != TypedConstantKind.Array)
                    prop.SetValue(newAttr, propVal.Value);
                else
                {
                    Array valArray = Array.CreateInstance(prop.PropertyType.GetElementType(), propVal.Values.Length);
                    for (int i = 0; i < valArray.Length; i++)
                        valArray.SetValue(propVal.Values[i].Value, i);
                    prop.SetValue(newAttr, valArray);
                }
            }

            return newAttr;
        }

        public static T? GetSymbolAttribute<T>(this ISymbol sym) where T : Attribute
        {
            var attrType = typeof(T);
            var attrName = "" + attrType.Name;
            var attrs = sym.GetAttributes();
            T? resultAttr = null;

            foreach (var attr in attrs)
                if (attr.AttributeClass?.Name.Contains(attrName) == true)
                {
                    resultAttr = attr.CreateFromAttributeData<T>();

                    if (resultAttr != null)
                        break;
                }
            return resultAttr;
        }

        public static T[] GetSymbolAttributes<T>(this ISymbol sym) where T : Attribute
        {
            var attrType = typeof(T);
            var attrName = "" + attrType.Name;
            var attrs = sym.GetAttributes();
            List<T> resultAttr = new();

            foreach (var attr in attrs)
                if (attr.AttributeClass?.Name.Contains(attrName) == true)
                {
                    var typedAttr = attr.CreateFromAttributeData<T>();

                    if (typedAttr != null)
                        resultAttr.Add(typedAttr);
                }

            return resultAttr.ToArray();
        }

        public static bool HasAttribute(this ISymbol sym, string attrName)
        {
            var attrs = sym.GetAttributes();
            foreach (var attr in attrs)
                if (attr.AttributeClass?.Name.Contains(attrName) == true)
                    return true;
            return false;
        }

        public static IPropertySymbol? GetPathProperty(this ITypeSymbol objType, string path)
        {
            var pathParts = path.Split('.');
            var type = objType;
            IPropertySymbol? nestedProp = null;
            for (int i = 0; i < pathParts.Length; i++)
            {
                nestedProp = type.GetClassProperty(pathParts[i]);
                if (nestedProp == null)
                    return null;
                type = nestedProp.Type as INamedTypeSymbol;
                if (type == null)
                    return null;
            }
            return nestedProp;
        }

        public static string GetPathPropertyRightPath(this ITypeSymbol objType, string path)
        {
            var resultPath = "";
            var pathParts = path.Split('.');
            var type = objType;
            IPropertySymbol? nestedProp = null;

            for (int i = 0; i < pathParts.Length - 1; i++)
            {
                nestedProp = type.GetClassProperty(pathParts[i]);
                Debug.Assert(nestedProp is not null, "The path " + path + " must exists in type " + objType.ToDisplayString());
                type = nestedProp.Type as INamedTypeSymbol;
                Debug.Assert(type != null);
                var nullableSuffix = "";

                if (type.NullableAnnotation == NullableAnnotation.Annotated
                    || type.SpecialType == SpecialType.System_Nullable_T)
                    nullableSuffix = "?";

                resultPath += pathParts[i] + nullableSuffix + ".";
            }
            if (pathParts.Length > 0)
                resultPath += pathParts[pathParts.Length - 1];
            return resultPath;
        }

        public static IPropertySymbol? GetClassProperty(this ITypeSymbol sym, string propertyName)
        {
            var members = sym.GetMembers(propertyName);
            if (members.Length == 0)
                return null;
            else return members[0] as IPropertySymbol;
        }

        public static bool CheckNotifiedFieldValidity(this IFieldSymbol f, DiagnosticCollector diag)
        {
            var fieldName = f.Name;

            var loc = f.Locations.FirstOrDefault();
            diag.SetCurrentLocation(loc);
            if (f.DeclaredAccessibility != Accessibility.Private && f.DeclaredAccessibility != Accessibility.Protected)
            {
                var ddesc = new DiagnosticDescriptor("VM011", "Invalid access modifier",
                    $"The field {fieldName} must be private or protected", "ViewModelPlus",
                    DiagnosticSeverity.Error, true);

                diag.Add(ddesc);
                return false;
            }

            var PropertyName = CapitalizeFirstLetter(fieldName, out var modified);

            if (modified == false)
            {
                var ddesc = new DiagnosticDescriptor("VM013", "Invalid field name",
                    $"The field {fieldName} must start with small letter or underscore _", "ViewModelPlus",
                    DiagnosticSeverity.Error, true);
                diag.Add(ddesc);
                return false;
            }
            return true;
        }

        public static void CheckPropertyValidatorMethod(this IMethodSymbol m, PropertyValidatorAttribute attr, DiagnosticCollector diagnostic)
        {
            var loc = m.Locations.FirstOrDefault();

            diagnostic.SetCurrentLocation(loc);

            if (m.ReturnType.ToDisplayString().Contains("bool") == false)
            {
                var ddesc = new DiagnosticDescriptor("VM019", "Invalid return type",
                    $"The validation method {m.Name} must return bool", "ViewModelPlus",
                    DiagnosticSeverity.Error, true);
                diagnostic.Add(ddesc);
            }
            if (m.Parameters.Length != 1)
            {
                var ddesc = new DiagnosticDescriptor("VM021", "Invalid validation method",
                    $"The validation method {m.Name} should have exactly one parameter", "ViewModelPlus",
                    DiagnosticSeverity.Error, true);

                diagnostic.Add(ddesc);
            }
        }

        public static void CheckModelValidatorMethod(this IMethodSymbol m, DiagnosticCollector dc)
        {
            var loc = m.Locations.FirstOrDefault();

            dc.SetCurrentLocation(loc);

            if (!m.ReturnType.ToDisplayString().Contains("bool"))
            {
                var ddesc = new DiagnosticDescriptor("VM019", "Invalid return type",
                    $"The validation method {m.Name} must return bool", "ViewModelPlus",
                    DiagnosticSeverity.Error, true);
                dc.Add(ddesc);
            }
            if (m.Parameters.Length != 0)
            {
                var ddesc = new DiagnosticDescriptor("VM022", "Invalid model validation method",
                    $"The model validation method {m.Name} shouldn't have any parameters", "ViewModelPlus",
                    DiagnosticSeverity.Error, true);

                dc.Add(ddesc);
            }
        }

        public static bool IsValidSynchronousExceptionMethod(this MethodDeclarationSyntax method)
        {
            if (!method.Modifiers.Any(modifier => modifier.ValueText == "private"))
                return false;
            if (method.Modifiers.Any(modifier => modifier.ValueText == "async"))
                return false;

            var returnType = method.ReturnType.ToString();
            if (returnType == "Task"
                || returnType.StartsWith("Task<")
                || returnType == "System.Threading.Tasks.Task"
                || returnType.StartsWith("System.Threading.Tasks.Task<")
                || returnType == "global::System.Threading.Tasks.Task"
                || returnType.StartsWith("global::System.Threading.Tasks.Task<"))
                return false;

            CapitalizeFirstLetter(method.Identifier.ValueText, out var modified);
            return modified;
        }

        public static void CheckAsyncTask(this IMethodSymbol m, DiagnosticCollector diagnostic)
        {
            var loc = m.Locations.FirstOrDefault();

            diagnostic.SetCurrentLocation(loc);

            if (m.DeclaredAccessibility != Accessibility.Private)
            {
                var ddesc = new DiagnosticDescriptor("VM015", "Invalid access modifier",
                    $"The method {m.Name} must be private", "ViewModelPlus",
                    DiagnosticSeverity.Error, true);
                diagnostic.Add(ddesc);
            }

            if (!m.IsAsync)
            {
                var ddesc = new DiagnosticDescriptor("VM016", "Method must be asyncronous",
                    $"The method {m.Name} must be asynchronous", "ViewModelPlus",
                    DiagnosticSeverity.Error, true);
                diagnostic.Add(ddesc);
            }

            bool isTaskReturn = m.ReturnType is INamedTypeSymbol rt
                && rt.Name == "Task"
                && rt.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks";

            if (!isTaskReturn)
            {
                var ddesc = new DiagnosticDescriptor("VM017", "Method return type must be Task",
                    $"The method {m.Name} must have the return type Task", "ViewModelPlus",
                    DiagnosticSeverity.Error, true);
                diagnostic.Add(ddesc);
            }

            CapitalizeFirstLetter(m.Name, out var modified);
            if (modified == false)
            {
                var ddesc = new DiagnosticDescriptor("VM018", "Invalid method name",
                    $"The method {m.Name} must start with small letter or underscore _", "ViewModelPlus",
                    DiagnosticSeverity.Error, true);
                diagnostic.Add(ddesc);
            }
        }

        public static void CheckSynchronousExceptionMethod(this IMethodSymbol method, DiagnosticCollector diagnostic)
        {
            diagnostic.SetCurrentLocation(method.Locations.FirstOrDefault());

            if (method.DeclaredAccessibility != Accessibility.Private)
            {
                diagnostic.Add(new DiagnosticDescriptor("VM027", "Invalid access modifier",
                    $"The method {method.Name} must be private", "ViewModelPlus",
                    DiagnosticSeverity.Error, true));
            }

            if (method.IsAsync)
            {
                diagnostic.Add(new DiagnosticDescriptor("VM028", "Method must be synchronous",
                    $"The method {method.Name} cannot be asynchronous", "ViewModelPlus",
                    DiagnosticSeverity.Error, true));
            }

            if (method.ReturnType is INamedTypeSymbol returnType
                && returnType.Name == "Task"
                && returnType.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks")
            {
                diagnostic.Add(new DiagnosticDescriptor("VM029", "Method return type cannot be Task",
                    $"The method {method.Name} must not return Task; use NotifyTask for asynchronous methods", "ViewModelPlus",
                    DiagnosticSeverity.Error, true));
            }

            CapitalizeFirstLetter(method.Name, out var modified);
            if (!modified)
            {
                diagnostic.Add(new DiagnosticDescriptor("VM030", "Invalid method name",
                    $"The method {method.Name} must start with a lowercase letter or underscore _", "ViewModelPlus",
                    DiagnosticSeverity.Error, true));
            }
        }
    }
}
