using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.Emit;
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using ViewModelPlus.ParsedEntities;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.ComponentModel;
using System.Diagnostics;

namespace ViewModelPlus
{
	[Generator]
	internal class Generator : IIncrementalGenerator
	{
		public void Initialize(IncrementalGeneratorInitializationContext context)
		{
			//Code Generation pipeline
			var viewModelClassProvider = context.SyntaxProvider.ForAttributeWithMetadataName<ViewModelClass>("ViewModelPlus." + nameof(ExtendViewModelAttribute),
					static (node, cancellationToken) => true
					,
					static (context, cancellationToken) =>
					{
						var associatedClass = context.TargetSymbol as INamedTypeSymbol;

						var attr = context.Attributes[0].CreateFromAttributeData<ExtendViewModelAttribute>();

						return ViewModelClass.Create(associatedClass, attr);
					});

			var notifyPropertyProvider = context.SyntaxProvider.ForAttributeWithMetadataName<NotifiedProperty>("ViewModelPlus." + nameof(NotifyPropertyAttribute),
				static (node, cancellationToken) =>
				{
					var field = node.Parent?.Parent as FieldDeclarationSyntax;
					if (field == null)
						return false;
					return field.IsValidNotifiedField();
				},
				static (context, cancellationToken) =>
				{
					var attr = context.Attributes[0].CreateFromAttributeData<NotifyPropertyAttribute>();

					var associatedField = (IFieldSymbol)context.TargetSymbol;

					var alsoNotify = associatedField.GetSymbolAttribute<AlsoNotifyAttribute>();

					var dependsOn = associatedField.GetSymbolAttribute<DependsOnAttribute>();

					return NotifiedProperty.Create(associatedField, attr, alsoNotify, dependsOn);
				});

			//process depends on attributes placed on properties
			var dependsOnProvider = context.SyntaxProvider.ForAttributeWithMetadataName<PropertyDependsOn>("ViewModelPlus." + nameof(DependsOnAttribute),
				static (node, cancellationToken) => node is BasePropertyDeclarationSyntax
				,
				static (context, cancellationToken) =>
				{
					var attr = context.Attributes[0].CreateFromAttributeData<DependsOnAttribute>();

					var prop =(IPropertySymbol)context.TargetSymbol;

					return PropertyDependsOn.Create(prop, attr);
				});

			var propertyValidatorProvider = context.SyntaxProvider.ForAttributeWithMetadataName<PropertyValidator>("ViewModelPlus." + nameof(PropertyValidatorAttribute),
				static (node, cancellationToken) =>
				{
					var method = (MethodDeclarationSyntax)node;
					return method.IsValidPropertyValidatorMethod();
				},
				static (context, cancellationToken) =>
				{

					var attr = context.Attributes[0].CreateFromAttributeData<PropertyValidatorAttribute>();

					var method = (IMethodSymbol)context.TargetSymbol;

					return PropertyValidator.Create(method, attr);

				});

			var modelValidatorProvider = context.SyntaxProvider.ForAttributeWithMetadataName<ClassModelValidator>("ViewModelPlus." + nameof(ModelValidatorAttribute),
				static (node, cancellationToken) =>
				{
					var method = (MethodDeclarationSyntax)node;
					return method.IsValidModelValidatorMethod();
				},
				static (context, cancellationToken) =>
				{
					var attr = context.Attributes[0].CreateFromAttributeData<ModelValidatorAttribute>();

					var method = (IMethodSymbol)context.TargetSymbol;

					return ClassModelValidator.Create(method, attr);
				});

			var notifyTaskProvider = context.SyntaxProvider.ForAttributeWithMetadataName<NotifiedTask>("ViewModelPlus." + nameof(NotifyTaskAttribute),
				static (node, cancellationToken) =>
				{
					var method = (MethodDeclarationSyntax)node;
					return method.IsValidAsyncTask();
				},
				static (context, cancellationToken) =>
				{
					var attr = context.Attributes[0].CreateFromAttributeData<NotifyTaskAttribute>();

					var associatedMethod = (IMethodSymbol)context.TargetSymbol;

					return NotifiedTask.Create(associatedMethod, attr);
				});

			//Combining sources
			var viewModelsWithNotifyProperties = viewModelClassProvider
				.Combine(notifyPropertyProvider.Collect())
				.Select(
				static (classDataPair, cancellationToken) =>
				{
					var classDescriptor = classDataPair.Left;
					var attachedData = classDataPair.Right;
					return (classDescriptor, notifiedProperties: attachedData
					.Where(e => e.FullClassName == classDescriptor.FullClassName)
					.ToEquatableSet());
				});

			var viewModelsWithDependsOn = viewModelsWithNotifyProperties
				.Combine(dependsOnProvider.Collect())
				.Select(
				static (classDataTuple, cancellationToken) =>
				{
					var classDescriptor = classDataTuple.Left.classDescriptor;
					var notifiedProperties = classDataTuple.Left.notifiedProperties;
					var attachedData = classDataTuple.Right;
					return (classDescriptor, notifiedProperties,
					dependsOn: attachedData
					.Where(e => e.FullClassName == classDescriptor.FullClassName)
					.ToEquatableSet());
				});

			var viewModelsWithPropertyValidators = viewModelsWithDependsOn
				.Combine(propertyValidatorProvider.Collect())
				.Select(
				static (classDataTuple, cancellationToken) =>
				{
					var classDescriptor = classDataTuple.Left.classDescriptor;
					var notifiedProperties = classDataTuple.Left.notifiedProperties;
					var dependsOn = classDataTuple.Left.dependsOn;
					var attachedData = classDataTuple.Right;
					return (classDescriptor, notifiedProperties, dependsOn,
					propertyValidators: attachedData
					.Where(e => e.FullClassName == classDescriptor.FullClassName)
					.ToEquatableSet());
				});

			var viewModelsWithModelValidators = viewModelsWithPropertyValidators
				.Combine(modelValidatorProvider.Collect())
				.Select(
				static (classDataTuple, cancellationToken) =>
				{
					var classDescriptor = classDataTuple.Left.classDescriptor;
					var notifiedProperties = classDataTuple.Left.notifiedProperties;
					var dependsOn = classDataTuple.Left.dependsOn;
					var propertyValidators = classDataTuple.Left.propertyValidators;
					//if there are several model validators, only last one is considered
					var modelValidators = classDataTuple.Right
					.Where(e => e.FullClassName == classDescriptor.FullClassName)
					.ToImmutableArray();

					var modelValidator = modelValidators.LastOrDefault();

					if (modelValidators.Length > 1)
					{
						var ddesc = new DiagnosticDescriptor("VM022", "Multiple model validators",
							$"Model validator was already defined ({modelValidators[0].MethodName})", "ViewModelPlus",
							DiagnosticSeverity.Error, true);
						//var loc = modelValidators[0].Location;
						//var diag = Diagnostic.Create(ddesc, loc);
					}

					return (classDescriptor, notifiedProperties, dependsOn, propertyValidators,
					modelValidator: modelValidators.Where(e => e.FullClassName == classDescriptor.FullClassName).LastOrDefault());
				});


			var viewModelsWithTasks = viewModelsWithModelValidators
				.Combine(notifyTaskProvider.Collect())
				.Select(
				static (classDataTuple, cancellationToken) =>
				{
					var classDescriptor = classDataTuple.Left.classDescriptor;
					var notifiedProperties = classDataTuple.Left.notifiedProperties;
					var dependsOn = classDataTuple.Left.dependsOn;
					var propertyValidators = classDataTuple.Left.propertyValidators;
					var modelValidator = classDataTuple.Left.modelValidator;
					var attachedData = classDataTuple.Right;
					return (classDescriptor, notifiedProperties, dependsOn, propertyValidators, modelValidator,
					taskNotifiers: attachedData.Where(e => e.FullClassName == classDescriptor.FullClassName).ToEquatableSet());
				});


			//var genCounters=new SortedDictionary<string, int>();

			context.RegisterSourceOutput(viewModelsWithTasks,
				static (context, viewModel) =>
				{
					var classDescriptor = viewModel.classDescriptor;
					var notifiedProperties = viewModel.notifiedProperties;
					var dependsOn = viewModel.dependsOn;
					var propertyValidators = viewModel.propertyValidators;
					var modelValidators = viewModel.modelValidator;
					var notifiedTasks = viewModel.taskNotifiers;

					var analyzer = new ViewModelAnalyzer(classDescriptor, notifiedProperties,
						dependsOn, propertyValidators, modelValidators, notifiedTasks);

					var dotPos = viewModel.classDescriptor.FullClassName.LastIndexOf('.');

					var className = viewModel.classDescriptor.FullClassName.Substring(dotPos + 1);

					VMTemplate template = new VMTemplate(analyzer);

					//if (genCounters.ContainsKey(className) == false)
					//	genCounters[className] = 0;

					//template.GenerationCounter = genCounters[className];
					//genCounters[className] += 1;

					var source = template.TransformText();

					var sourceFile = SourceText.From(source, Encoding.UTF8);

					context.AddSource($"{className}.g.cs", sourceFile);


					//report analyzer diagnostics

					DiagnosticCollector dc = new();

					analyzer.Check(dc);

					foreach (var d in dc.Diagnostics)
						context.ReportDiagnostic(d);
				});

			/***************** Diagnostics pipeline*****************************/


			var notifyPropertyDiagnostics = context.SyntaxProvider
				.ForAttributeWithMetadataName("ViewModelPlus." + nameof(NotifyPropertyAttribute),
				static (node, cancellationToken) =>
				{
					return node.Parent?.Parent is FieldDeclarationSyntax;
				}
				,
				static (context, cancellationToken) =>
				{
					var attr = context.Attributes[0].CreateFromAttributeData<NotifyPropertyAttribute>();

					var associatedField = (IFieldSymbol)context.TargetSymbol;

					DiagnosticCollector dc = new();

					associatedField.CheckNotifiedFieldValidity(dc);

					return dc.Diagnostics.ToEquatableSet();
				});
			context.RegisterSourceOutput(notifyPropertyDiagnostics, (context, diagnostics) =>
			{
				foreach (var d in diagnostics)
					context.ReportDiagnostic(d);
			});

			//this provider only checks that notify nested is paired with notifyproperty
			var notifyNestedPropertyDiagnostics = context.SyntaxProvider.ForAttributeWithMetadataName("ViewModelPlus." + nameof(NotifyNestedPropertyAttribute),
				static (node, cancellationToken) => true,
				(context, cancellationToken) =>
				{
					var associatedField = (IFieldSymbol)context.TargetSymbol;
					var loc = context.TargetSymbol.Locations.Length > 0 ? context.TargetSymbol.Locations[0] : Location.None;

					DiagnosticCollector dc = new();
					dc.SetCurrentLocation(loc);

					foreach (var attr in context.Attributes)
					{
						var nna = attr.CreateFromAttributeData<NotifyNestedPropertyAttribute>(dc);
						var subProp = associatedField.Type.GetPathProperty(nna.Path);

						if (subProp == null)
						{
							var ddesc = new DiagnosticDescriptor("VM014", "Invalid path",
						$"The path {nna.Path} doesn't point to a property name", "ViewModelPlus",
						DiagnosticSeverity.Error, true);

							dc.Add(ddesc);
						}
					}

					var na = associatedField.GetSymbolAttribute<NotifyPropertyAttribute>();
					//check notify property exists
					if (na is null)
					{
						var ddesc = new DiagnosticDescriptor("VM014", "NotifyNestedProperty is ignored.",
					$"The NotifyNestedProperty should be placed on a property that have the NotifyProperty attribute", "ViewModelPlus",
					DiagnosticSeverity.Error, true);

						dc.Add(ddesc);
					}
					//check field is reference type
					if (!associatedField.Type.IsReferenceType)
					{
						var ddesc = new DiagnosticDescriptor("VM010", $"Invalid attributes applied to the field",
							$"You cannot apply {nameof(NotifyNestedPropertyAttribute)} to a non class type field", "ViewModelPlus",
							DiagnosticSeverity.Error, true);
						dc.Add(ddesc);
					}

					return dc.Diagnostics.ToEquatableSet();
				});

			context.RegisterSourceOutput(notifyNestedPropertyDiagnostics, (context, diagnostics) =>
			{
				foreach (var d in diagnostics)
					context.ReportDiagnostic(d);
			});

			//process depends on attributes placed on fields
			//we only check that NotifyProperty attribute is placed also
			var dependsOnFieldsDiagnostics = context.SyntaxProvider.ForAttributeWithMetadataName("ViewModelPlus." + nameof(DependsOnAttribute),
				static (node, cancellationToken) =>
				{
					return node.Parent?.Parent is FieldDeclarationSyntax;
				},
				(context, cancellationToken) =>
				{
					var f = (IFieldSymbol)context.TargetSymbol;

					var loc = f.Locations.Length > 0 ? f.Locations[0] : Location.None;

					DiagnosticCollector dc = new();

					dc.SetCurrentLocation(loc);

					var npa = f.GetSymbolAttribute<NotifyPropertyAttribute>();

					if (npa is null)
					{
						var ddesc = new DiagnosticDescriptor("VM010", "Invalid attribute applied to the field",
						$"You can't apply {nameof(DependsOnAttribute)} to a field without adding the {nameof(NotifyPropertyAttribute)}", "ViewModelPlus",
						DiagnosticSeverity.Error, true);

						dc.Add(ddesc);
					}

					return dc.Diagnostics.ToEquatableSet();
				});

			context.RegisterSourceOutput(dependsOnFieldsDiagnostics, (context, diagnostics) =>
			{
				foreach (var d in diagnostics)
					context.ReportDiagnostic(d);
			});

			//check also notify properties
			var alsoNotifyDiagnostics = context.SyntaxProvider.ForAttributeWithMetadataName("ViewModelPlus." + nameof(AlsoNotifyAttribute),
				static (node, cancellationToken) => true,
				(context, cancellationToken) =>
				{
					var loc = context.TargetSymbol.Locations.Length > 0 ? context.TargetSymbol.Locations[0] : Location.None;

					DiagnosticCollector dc = new();

					dc.SetCurrentLocation(loc);

					var attr = context.Attributes[0].CreateFromAttributeData<AlsoNotifyAttribute>(dc);

					var field = (IFieldSymbol)context.TargetSymbol;

					var na = field.GetSymbolAttribute<NotifyPropertyAttribute>();

					if (na is null)
					{
						var ddesc = new DiagnosticDescriptor("VM014", "AlsoNotify is ignored.",
					$"The AlsoNotifyAttribute should be placed on a field that have the NotifyProperty attribute", "ViewModelPlus",
					DiagnosticSeverity.Error, true);
						dc.Add(loc, ddesc);
					}

					return dc.Diagnostics.ToEquatableSet();
				});

			context.RegisterSourceOutput(alsoNotifyDiagnostics, (context, diagnostics) =>
			{
				foreach (var d in diagnostics)
					context.ReportDiagnostic(d);
			});

			var propertyValidatorDiagnostics = context.SyntaxProvider
				.ForAttributeWithMetadataName("ViewModelPlus." + nameof(PropertyValidatorAttribute),
				static (node, cancellationToken) =>
				{
					return node is MethodDeclarationSyntax;
				},
				static (context, cancellationToken) =>
				{
					var loc = context.TargetSymbol.Locations.Length > 0 ? context.TargetSymbol.Locations[0] : Location.None;

					DiagnosticCollector dc = new();

					dc.SetCurrentLocation(loc);

					var attr = context.Attributes[0].CreateFromAttributeData<PropertyValidatorAttribute>(dc);

					Debug.Assert(attr is not null);

					var method = (IMethodSymbol)context.TargetSymbol;

					method.CheckPropertyValidatorMethod(attr, dc);

					return dc.Diagnostics.ToEquatableSet();

				});

			context.RegisterSourceOutput(propertyValidatorDiagnostics, (context, diagnostics) =>
			{
				foreach (var d in diagnostics)
					context.ReportDiagnostic(d);
			});

			var modelValidatorDiagnostics = context.SyntaxProvider.ForAttributeWithMetadataName("ViewModelPlus." + nameof(ModelValidatorAttribute),
				static (node, cancellationToken) =>
				{
					return node is MethodDeclarationSyntax;
				},
				static (context, cancellationToken) =>
				{
					DiagnosticCollector dc = new();

					var method = (IMethodSymbol)context.TargetSymbol;

					method.CheckModelValidatorMethod(dc);

					return dc.Diagnostics.ToEquatableSet();
				});

			context.RegisterSourceOutput(modelValidatorDiagnostics, (context, diagnostics) =>
			{
				foreach (var d in diagnostics)
					context.ReportDiagnostic(d);
			});

			var notifyTaskDiagnostics = context.SyntaxProvider.
				ForAttributeWithMetadataName("ViewModelPlus." + nameof(NotifyTaskAttribute),
				static (node, cancellationToken) =>
				{
					return node is MethodDeclarationSyntax;
				},
				static (context, cancellationToken) =>
				{
					DiagnosticCollector dc = new();

					var attr = context.Attributes[0].CreateFromAttributeData<NotifyTaskAttribute>();

					var associatedMethod = (IMethodSymbol)context.TargetSymbol;

					associatedMethod.CheckAsyncTask(dc);

					return dc.Diagnostics.ToEquatableSet();
				});

			context.RegisterSourceOutput(notifyTaskDiagnostics, (context, diagnostics) =>
			{
				foreach (var d in diagnostics)
					context.ReportDiagnostic(d);
			});

			//var viewModelsWithNestedNotifyProperties = viewModelsWithNotifyProperties
			//	.Combine(notifyNestedPropertyDiagnostics.Collect())
			//	.Select((classDataPair, cancellationToken) =>
			//	{
			//		var classDescriptor = classDataPair.Left.classDescriptor;
			//		var notifiedProperties = classDataPair.Left.notifiedProperties;
			//		var alsoNotified = classDataPair.Right;

			//		var notifiedPropertyDic = notifiedProperties.ToImmutableDictionary(e=>e.FieldName);

			//		var thisClassNotifiedNestedProps=new List<NotifiedNestedProperty>();


			//		foreach(var nnp in alsoNotified)
			//		{
			//			if(nnp.FullClassName==classDescriptor.FullClassName
			//				&& notifiedPropertyDic.TryGetValue(nnp.FullClassName,out var np))
			//			{

			//			}

			//		}

			//		return (classDescriptor, notifiedProperties, notifiedNestedProperties: alsoNotified.Where(e =>
			//		e.FullClassName == classDescriptor.FullClassName).ToEquatableSet());
			//	});










			//context.RegisterSourceOutput(viewModelsWithTasks.Collect(),
			//	(context, viewModel) =>
			//	{
			//		foreach (var d in dc.Diagnostics)
			//			context.ReportDiagnostic(d);
			//		//dc.Clear();
			//	});
		}


		//private string produceSourceFile(ViewModelClass classDescriptor,EquatableSet<NotifiedProperty> notifiedProperties,
		//	)


		//public HashSet<INamedTypeSymbol> ProcessCompilation(Compilation compilation, CancellationToken cancellationToken)
		//{
		//	return ExtractEntities(compilation);
		//}

		//private HashSet<INamedTypeSymbol> ExtractEntities(Compilation compilation)
		//{
		//	var symbols = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

		//	var refAssembly = compilation.Assembly;

		//	readNamespaceTypes(refAssembly.GlobalNamespace, ref symbols);
		//	return symbols;
		//}
		//private void readNamespaceTypes(INamespaceSymbol ns, ref HashSet<INamedTypeSymbol> symbolList)
		//{
		//	foreach (var ts in ns.GetTypeMembers())
		//	{
		//		if (ts.TypeKind != TypeKind.Class)
		//			continue;
		//		var attrs = ts.GetAttributes();
		//		bool isVMEntity = false;
		//		foreach (var attr in attrs)
		//			if (attr.AttributeClass.Name.Contains("ExtendViewModelAttribute"))
		//				isVMEntity = true;
		//		if (isVMEntity)
		//			symbolList.Add(ts);
		//	}
		//	foreach (var subNs in ns.GetNamespaceMembers())
		//	{
		//		readNamespaceTypes(subNs, ref symbolList);
		//	}
		//}


		//private static string attributesSyntax = """

		//	namespace ViewModelPlus
		//	{
		//	[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
		//	class AlsoNotifyAttribute : Attribute
		//	{
		//		public AlsoNotifyAttribute(string otherProperty, params string[] otherProperties)
		//		{
		//			List<string> others = new List<string>();
		//			others.Add(otherProperty);
		//			foreach (var p in otherProperties)
		//				others.Add(p);
		//			OtherProperties = others.ToArray();
		//		}

		//		public string[] OtherProperties { private set; get; }
		//	}

		//	[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false)]
		//	class DependsOnAttribute : Attribute
		//	{
		//		public DependsOnAttribute(string dependentProp, params string[] dependentProps)
		//		{
		//			List<string> deps = new List<string>();
		//			deps.Add(dependentProp);
		//			deps.AddRange(dependentProps);
		//			OtherProperties = deps.ToArray();
		//		}
		//		public string[] OtherProperties { private set; get; }
		//	}

		//	[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
		//	class ExtendViewModelAttribute : Attribute
		//	{
		//		public bool Validate { set; get; } = true;

		//		public bool GenerateUnifiedBusyFlag { set; get; } = true;

		//		public bool GeneratePropertyLabels { set; get; } = true;

		//		public bool GeneratePropertyDescriptions { set; get; } = true;

		//		public bool HandleAsyncTaskExceptions { set; get; } = true;

		//		public bool GenerateUnifiedAsyncTaskExceptionProperty { set; get; } = true;

		//		public bool InvalidInitialState { set; get; } = false;
		//	}

		//	[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
		//	class ModelValidatorAttribute : Attribute
		//	{
		//		public ModelValidatorAttribute()
		//		{
		//		}
		//	}

		//	[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
		//	class NotifyPropertyAttribute : Attribute
		//	{
		//		public NotifyPropertyAttribute()
		//		{
		//		}

		//		public bool PrivateSetter { set; get; } = false;
		//	}

		//	[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
		//	class NotifyNestedPropertyAttribute : Attribute
		//	{
		//		public NotifyNestedPropertyAttribute(string propertyName, string path)
		//		{
		//			PropertyName = propertyName;
		//			Path = path;
		//		}
		//		public NotifyNestedPropertyAttribute(string propertyName)
		//		{
		//			PropertyName = propertyName;
		//			Path = propertyName;
		//		}
		//		public string PropertyName { private set; get; }
		//		public string Path { private set; get; }
		//		public string[] DependsOn { set; get; } = new string[0];
		//		public string[] AlsoNotify { set; get; } = new string[0];
		//	}

		//	[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
		//	class NotifyTaskAttribute : Attribute
		//	{

		//	}

		//	[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
		//	class PropertyValidatorAttribute : Attribute
		//	{
		//		public PropertyValidatorAttribute(string targetProperty)
		//		{
		//			TargetProperty = targetProperty;
		//		}

		//		public string TargetProperty { private set; get; }
		//	}
		//	}
		//	""";
	}
	//[Generator]
	//internal class Generator1 : ISourceGenerator
	//{
	//	public void Execute(GeneratorExecutionContext context)
	//	{

	//		var entities = ExtractEntities(context);
	//		foreach (var t in entities)
	//		{
	//			var diagnostics = new List<Diagnostic>();

	//			try
	//			{
	//				var attr = t.GetSymbolAttribute<ExtendViewModelAttribute>(context);

	//				if (attr == null)
	//					continue;

	//				var textGen = new VMTemplate(context, t, attr);
	//				textGen.Prepare();
	//				var text = textGen.TransformText();
	//				context.AddSource(textGen.RefViewModelClass.Name, text);
	//			}
	//			catch (Exception ex)
	//			{
	//				var ddesc = new DiagnosticDescriptor("VM030", "Unknown error",
	//				$"An unknown error happened " + ex.Message + "\r\n" + ex.StackTrace, "ViewModelPlus",
	//				DiagnosticSeverity.Error, true);
	//				var loc = t.Locations.Length > 0 ? t.Locations[0] : Location.None;
	//				context.ReportDiagnostic(Diagnostic.Create(ddesc, loc));
	//			}
	//		}
	//	}
	//	public void Initialize(GeneratorInitializationContext context)
	//	{

	//	}

	//	private HashSet<INamedTypeSymbol> ExtractEntities(Compilation compilation)
	//	{
	//		var symbols = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

	//		var refAssembly = compilation.Assembly;

	//		readNamespaceTypes(refAssembly.GlobalNamespace, ref symbols);
	//		return symbols;
	//	}
	//	private void readNamespaceTypes(INamespaceSymbol ns, ref HashSet<INamedTypeSymbol> symbolList)
	//	{
	//		foreach (var ts in ns.GetTypeMembers())
	//		{
	//			if (ts.TypeKind != TypeKind.Class)
	//				continue;
	//			var attrs = ts.GetAttributes();
	//			bool isVMEntity = false;
	//			foreach (var attr in attrs)
	//				if (attr.AttributeClass.Name.Contains("ExtendViewModelAttribute"))
	//					isVMEntity = true;
	//			if (isVMEntity)
	//				symbolList.Add(ts);
	//		}
	//		foreach (var subNs in ns.GetNamespaceMembers())
	//		{
	//			readNamespaceTypes(subNs, ref symbolList);
	//		}
	//	}


	//}
}
