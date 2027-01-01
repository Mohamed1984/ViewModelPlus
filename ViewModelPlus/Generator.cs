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
                    static (node, cancellationToken) => true,
                    static (context, cancellationToken) =>
                    {
                        var associatedClass = (INamedTypeSymbol)context.TargetSymbol;

                        var attr = context.Attributes[0].CreateFromAttributeData<ExtendViewModelAttribute>();

                        var externalGlobals = GeneratorUtils.GetExternalGlobalsExceptionHandlers(
                            context.SemanticModel.Compilation, associatedClass);

                        return ViewModelClass.Create(associatedClass, attr!, externalGlobals);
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
                static (node, cancellationToken) => node is BasePropertyDeclarationSyntax,
                static (context, cancellationToken) =>
                {
                    var attr = context.Attributes[0].CreateFromAttributeData<DependsOnAttribute>();

                    var prop = (IPropertySymbol)context.TargetSymbol;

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

            var notifyExceptionsProvider = context.SyntaxProvider.ForAttributeWithMetadataName<NotifiedExceptionMethod>("ViewModelPlus." + nameof(NotifyExceptionsAttribute),
                static (node, cancellationToken) =>
                {
                    var method = (MethodDeclarationSyntax)node;
                    return method.IsValidSynchronousExceptionMethod();
                },
                static (context, cancellationToken) =>
                {
                    var attr = context.Attributes[0].CreateFromAttributeData<NotifyExceptionsAttribute>();
                    var associatedMethod = (IMethodSymbol)context.TargetSymbol;
                    return NotifiedExceptionMethod.Create(associatedMethod, attr);
                });

            // Discover HandleException methods on [ExtendViewModel] classes and static ViewModelPlusGlobals classes
            var exceptionHandlerProvider = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, cancellationToken) =>
                    node is MethodDeclarationSyntax m && m.Identifier.ValueText == GeneratorUtils.HandleExceptionMethodName,
                static (context, cancellationToken) =>
                {
                    var methodSyntax = (MethodDeclarationSyntax)context.Node;
                    if (context.SemanticModel.GetDeclaredSymbol(methodSyntax, cancellationToken) is not IMethodSymbol methodSymbol)
                        return null;
                    return GeneratorUtils.ParseExceptionHandler(methodSymbol);
                })
                .Where(static e => e is not null)
                .Select(static (e, _) => e!);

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
                    var modelValidators = classDataTuple.Right
                    .Where(e => e.FullClassName == classDescriptor.FullClassName)
                    .ToImmutableArray();

                    return (classDescriptor, notifiedProperties, dependsOn, propertyValidators,
                    modelValidator: modelValidators.LastOrDefault());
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

            var viewModelsWithExceptionMethods = viewModelsWithTasks
                .Combine(notifyExceptionsProvider.Collect())
                .Select(
                static (classDataTuple, cancellationToken) =>
                {
                    var classDescriptor = classDataTuple.Left.classDescriptor;
                    var notifiedProperties = classDataTuple.Left.notifiedProperties;
                    var dependsOn = classDataTuple.Left.dependsOn;
                    var propertyValidators = classDataTuple.Left.propertyValidators;
                    var modelValidator = classDataTuple.Left.modelValidator;
                    var taskNotifiers = classDataTuple.Left.taskNotifiers;
                    var attachedData = classDataTuple.Right;
                    return (classDescriptor, notifiedProperties, dependsOn, propertyValidators, modelValidator,
                    taskNotifiers, exceptionNotifiers: attachedData.Where(e => e.FullClassName == classDescriptor.FullClassName).ToEquatableSet());
                });

            var viewModelsWithHandlers = viewModelsWithExceptionMethods
                .Combine(exceptionHandlerProvider.Collect())
                .Select(
                static (classDataTuple, cancellationToken) =>
                {
                    var classDescriptor = classDataTuple.Left.classDescriptor;
                    var notifiedProperties = classDataTuple.Left.notifiedProperties;
                    var dependsOn = classDataTuple.Left.dependsOn;
                    var propertyValidators = classDataTuple.Left.propertyValidators;
                    var modelValidator = classDataTuple.Left.modelValidator;
                    var taskNotifiers = classDataTuple.Left.taskNotifiers;
                    var exceptionNotifiers = classDataTuple.Left.exceptionNotifiers;
                    var allHandlers = classDataTuple.Right;

                    var localHandlers = allHandlers
                        .Where(e => !e.IsFromGlobals && e.OwnerFullClassName == classDescriptor.FullClassName)
                        .ToEquatableSet();

                    var globalHandlers = allHandlers
                        .Where(e => e.IsFromGlobals && e.NamespaceName == classDescriptor.NamespaceName)
                        .ToEquatableSet();

                    return (classDescriptor, notifiedProperties, dependsOn, propertyValidators, modelValidator,
                    taskNotifiers, exceptionNotifiers, localHandlers, globalHandlers);
                });

            context.RegisterSourceOutput(viewModelsWithHandlers,
                static (context, viewModel) =>
                {
                    var classDescriptor = viewModel.classDescriptor;
                    var notifiedProperties = viewModel.notifiedProperties;
                    var dependsOn = viewModel.dependsOn;
                    var propertyValidators = viewModel.propertyValidators;
                    var modelValidators = viewModel.modelValidator;
                    var notifiedTasks = viewModel.taskNotifiers;
                    var notifiedExceptionMethods = viewModel.exceptionNotifiers;
                    var localHandlers = viewModel.localHandlers;
                    var globalHandlers = viewModel.globalHandlers;

                    var analyzer = new ViewModelAnalyzer(classDescriptor, notifiedProperties,
                        dependsOn, propertyValidators, modelValidators, notifiedTasks,
                        notifiedExceptionMethods, localHandlers, globalHandlers);

                    var dotPos = viewModel.classDescriptor.FullClassName.LastIndexOf('.');

                    var className = dotPos >= 0
                        ? viewModel.classDescriptor.FullClassName.Substring(dotPos + 1)
                        : viewModel.classDescriptor.FullClassName;

                    VMTemplate template = new VMTemplate(analyzer);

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
                },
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
                    if (na is null)
                    {
                        var ddesc = new DiagnosticDescriptor("VM014", "NotifyNestedProperty is ignored.",
                    $"The NotifyNestedProperty should be placed on a property that have the NotifyProperty attribute", "ViewModelPlus",
                    DiagnosticSeverity.Error, true);

                        dc.Add(ddesc);
                    }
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

            var notifyExceptionsDiagnostics = context.SyntaxProvider
                .ForAttributeWithMetadataName("ViewModelPlus." + nameof(NotifyExceptionsAttribute),
                static (node, cancellationToken) => node is MethodDeclarationSyntax,
                static (context, cancellationToken) =>
                {
                    DiagnosticCollector dc = new();
                    var method = (IMethodSymbol)context.TargetSymbol;
                    method.CheckSynchronousExceptionMethod(dc);
                    return dc.Diagnostics.ToEquatableSet();
                });

            context.RegisterSourceOutput(notifyExceptionsDiagnostics, (context, diagnostics) =>
            {
                foreach (var d in diagnostics)
                    context.ReportDiagnostic(d);
            });

            // Diagnostics for HandleException methods (VM023, VM024, VM025)
            var exceptionHandlerDiagnostics = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, cancellationToken) =>
                    node is MethodDeclarationSyntax m && m.Identifier.ValueText == GeneratorUtils.HandleExceptionMethodName,
                static (context, cancellationToken) =>
                {
                    DiagnosticCollector dc = new();
                    var methodSyntax = (MethodDeclarationSyntax)context.Node;
                    if (context.SemanticModel.GetDeclaredSymbol(methodSyntax, cancellationToken) is IMethodSymbol methodSymbol)
                    {
                        methodSymbol.CheckExceptionHandlerMethod(dc);
                    }
                    return dc.Diagnostics.ToEquatableSet();
                });

            context.RegisterSourceOutput(exceptionHandlerDiagnostics, (context, diagnostics) =>
            {
                foreach (var d in diagnostics)
                    context.ReportDiagnostic(d);
            });

            // Diagnostics for ViewModelPlusGlobals class declarations (VM025, VM026)
            var globalsClassDiagnostics = context.SyntaxProvider.CreateSyntaxProvider(
                static (node, cancellationToken) =>
                    node is ClassDeclarationSyntax c && c.Identifier.ValueText == GeneratorUtils.GlobalsClassName,
                static (context, cancellationToken) =>
                {
                    DiagnosticCollector dc = new();
                    var classSyntax = (ClassDeclarationSyntax)context.Node;
                    if (context.SemanticModel.GetDeclaredSymbol(classSyntax, cancellationToken) is INamedTypeSymbol classSymbol)
                    {
                        classSymbol.CheckGlobalsClass(classSyntax, dc);
                    }
                    return dc.Diagnostics.ToEquatableSet();
                });

            context.RegisterSourceOutput(globalsClassDiagnostics, (context, diagnostics) =>
            {
                foreach (var d in diagnostics)
                    context.ReportDiagnostic(d);
            });
        }
    }
}
