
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

namespace ViewModelPlus
{
	internal static class GeneratorUtils
	{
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

			if (returnTypeName.StartsWith("Task") == false)
				return false;

			AsyncTaskDescriptor desc = new();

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

		//public static AsyncTaskDescriptor GetAsyncTaskDescriptor(this IMethodSymbol m)
		//{
		//	AsyncTaskDescriptor desc = new();

		//	desc.Method = m;
		//	desc.MethodName = CapitalizeFirstLetter(m.Name, out var modified);

		//	var returnType = m.ReturnType as INamedTypeSymbol;

		//	if (returnType.IsGenericType == false)
		//		desc.PureReturnType = null;
		//	else
		//		desc.PureReturnType = returnType.TypeArguments[0];

		//	var paramsDeclStr = "";

		//	var paramsStr = "";

		//	for (int i = 0; i < m.Parameters.Length; i++)
		//	{
		//		var param = m.Parameters[i];
		//		paramsDeclStr += param.ToDisplayString();

		//		paramsStr += param.Name;
		//		if (i < m.Parameters.Length - 1)
		//		{
		//			paramsDeclStr += ",";
		//			paramsStr += ",";
		//		}
		//	}

		//	desc.ParameterListDeclaration = paramsDeclStr;

		//	desc.ParameterList = paramsStr;

		//	return desc;
		//}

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
		//public static string GetAttributeArguments(AttributeData data)
		//{
		//	var result = "";
		//	for (int i = 0; i < data.ConstructorArguments.Length; i++)
		//	{
		//		var arg = data.ConstructorArguments[i];
		//		result += arg.ToCSharpString();
		//		if (i != data.ConstructorArguments.Length - 1)
		//			result += ", ";
		//	}
		//	if (data.ConstructorArguments.Length > 0 && data.NamedArguments.Length > 0)
		//		result += ",";
		//	for (int i = 0; i < data.NamedArguments.Length; i++)
		//	{
		//		var param = data.NamedArguments[i];
		//		result += param.Key + "=" + param.Value.ToCSharpString();
		//		if (i != data.NamedArguments.Length - 1)
		//			result += ",";
		//	}
		//	return result;
		//}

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
						//get all arguments with the same type that are adjacent to this
						//argument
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
					else //if(constParam.IsParams==false)
						 //if (constParam.Kind == SymbolKind.ArrayType
					/*&& constParam.IsParams==false
					&& constArgs[j].Kind != TypedConstantKind.Array)*/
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
				else if (constParam.HasExplicitDefaultValue)//create default value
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
			catch (Exception ex)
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

		//gets the right assignable path name of this path
		//simply add '?' to nullable properties whenever necessary
		public static string GetPathPropertyRightPath(this ITypeSymbol objType, string path)
		{
			var resultPath = "";
			var pathParts = path.Split('.');
			var type = objType;
			IPropertySymbol? nestedProp = null;

			//we don't add ? to the last segment in path 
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


		//public static IPropertySymbol[] GetClassProperties(this ITypeSymbol sym)
		//{
		//	var propSet = new HashSet<IPropertySymbol>(SymbolEqualityComparer.Default);
		//	do
		//	{
		//		var members = sym.GetMembers();
		//		var props = from p in members
		//					where p.Kind == SymbolKind.Property
		//					select p as IPropertySymbol;
		//		propSet.UnionWith(props.ToArray());
		//		sym = sym.BaseType;
		//	} while (sym != null);
		//	return propSet.ToArray();
		//}

		public static IPropertySymbol? GetClassProperty(this ITypeSymbol sym, string propertyName)
		{
			var members = sym.GetMembers(propertyName);
			if (members.Length == 0)
				return null;
			else return members[0] as IPropertySymbol;
		}

		//public static IFieldSymbol[] GetClassFields(this INamedTypeSymbol sym)
		//{
		//	var fieldSet = new HashSet<IFieldSymbol>(SymbolEqualityComparer.Default);
		//	do
		//	{
		//		var members = sym.GetMembers();
		//		var fields = from p in members
		//					 where p.Kind == SymbolKind.Field
		//					 select p as IFieldSymbol;
		//		fieldSet.UnionWith(fields.ToArray());
		//		sym = sym.BaseType;
		//	} while (sym != null);
		//	return fieldSet.ToArray();
		//}

		//public static IMethodSymbol[] GetClassMethods(this INamedTypeSymbol sym)
		//{
		//	var fieldSet = new HashSet<IMethodSymbol>(SymbolEqualityComparer.Default);
		//	do
		//	{
		//		var members = sym.GetMembers();
		//		var methods = from p in members
		//					  where p.Kind == SymbolKind.Method
		//					  select p as IMethodSymbol;
		//		fieldSet.UnionWith(methods.ToArray());
		//		sym = sym.BaseType;
		//	} while (sym != null);
		//	return fieldSet.ToArray();
		//}

		public static bool CheckNotifiedFieldValidity(this IFieldSymbol f, DiagnosticCollector diag)
		{
			//only private fields that start with _ or small letters are accepted

			var fieldName = f.Name;

			var loc = f.Locations.FirstOrDefault();
			diag.SetCurrentLocation(loc);
			//must be private field
			if (f.DeclaredAccessibility != Accessibility.Private && f.DeclaredAccessibility != Accessibility.Protected)
			{
				var ddesc = new DiagnosticDescriptor("VM011", "Invalid access modifier",
					$"The field {fieldName} must be private or protected", "ViewModelPlus",
					DiagnosticSeverity.Error, true);

				diag.Add(ddesc);
				return false;
			}

			//and with first letter small or underscore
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
			//else
			//{
			//	var propName = attr.TargetProperty;
			//	//try to form two possible field names
			//	char firstLetter = char.ToLower(propName[0]);

			//	var propNameTruncated = propName.Substring(1);
			//	var fieldName1 = "" + firstLetter + propNameTruncated;
			//	var fieldName2 = "_" + firstLetter + propNameTruncated;

			//	var field1 = m.ContainingType.GetMembers(fieldName1).FirstOrDefault() as IFieldSymbol;
			//	var field2 = m.ContainingType.GetMembers(fieldName2).FirstOrDefault() as IFieldSymbol;

			//	var field = field1 ?? field2;

			//	if (field == null)
			//	{
			//		var ddesc = new DiagnosticDescriptor("VM020", "Target property does not exist",
			//		$"The validation method {m.Name} target property {attr.TargetProperty} does not exist", "ViewModelPlus",
			//		DiagnosticSeverity.Error, true);
			//		diagnostic.Add(ddesc);
			//	}
			//	else
			//	{
			//		var na=field.GetSymbolAttribute<NotifyPropertyAttribute>();



			//		if (field.Type.Name != m.Parameters[0].Type.Name)
			//		{
			//			var ddesc = new DiagnosticDescriptor("VM021", "Invalid validation method",
			//			$"The validation method {m.Name} should have exactly one parameter that has a type identical to the property type", "ViewModelPlus",
			//			DiagnosticSeverity.Error, true);
			//			diagnostic.Add(ddesc);
			//		}
			//	}
			//}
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

			var returnTypeName = m.ReturnType.Name;

			if (returnTypeName.StartsWith("Task") == false)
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
	}
}