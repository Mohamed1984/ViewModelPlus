using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Text;
using ViewModelPlus.ParsedEntities;

namespace ViewModelPlus
{
	internal class ViewModelAnalyzer
	{
		public ViewModelAnalyzer(ViewModelClass viewModelClass,
			EquatableSet<NotifiedProperty> notifiedProps,
			EquatableSet<PropertyDependsOn> dependsOn,
			EquatableSet<PropertyValidator> propertyValidators,
			ClassModelValidator? classModelValidator,
			EquatableSet<NotifiedTask> notifiedTasks)
		{
			ViewModelClass = viewModelClass;
			_notifiedProps = notifiedProps;
			_dependsOn = dependsOn;
			_propertyValidators = propertyValidators;
			_classModelValidator = classModelValidator;
			_notifiedTasks = notifiedTasks;
		}

		public ViewModelClass ViewModelClass { private set; get; }
		private EquatableSet<NotifiedProperty> _notifiedProps;
		private EquatableSet<PropertyDependsOn> _dependsOn;
		private EquatableSet<PropertyValidator> _propertyValidators;
		private ClassModelValidator? _classModelValidator;
		private EquatableSet<NotifiedTask> _notifiedTasks;



		public IEnumerable<AsyncTaskDescriptor> GetAsyncTaskDescriptors()
		{
			return _notifiedTasks.Select(e => e.AsyncTaskDescriptor);
		}


		public void Check(DiagnosticCollector dc)
		{
			SortedDictionary<string, PropertyDescriptor> descs = new();

			foreach (var np in _notifiedProps)
			{
				var pd = np.PropertyDescriptor;
				descs[pd.PropertyName] = pd;
				foreach (var npd in np.PropertyDescriptor.NestedProps)
					descs[npd.PropertyName] = npd;
			}

			foreach (var pv in _propertyValidators)
			{
				var attrPropValidation = pv.Attribute;
				if (descs.ContainsKey(attrPropValidation.TargetProperty) == false)
				{
					var ddesc = new DiagnosticDescriptor("VM020", "Target property does not exist",
						$"The validation method {pv.MethodName} target property {attrPropValidation.TargetProperty} does not exist", "ViewModelPlus",
						DiagnosticSeverity.Error, true);
					var loc = pv.Location;
					dc.Add(loc, ddesc);
					continue;
				}
				var targetProp = descs[attrPropValidation.TargetProperty];

				if (pv.ParameterType != targetProp.TypeName)
				{
					var ddesc = new DiagnosticDescriptor("VM021", "Invalid validation method",
					$"The validation method {pv.MethodName} should have exactly one parameter that has a type identical to the property type", "ViewModelPlus",
						DiagnosticSeverity.Error, true);
					var loc = pv.Location;
					dc.Add(loc, ddesc);
					continue;
				}
			}
		}

		public IEnumerable<PropertyDescriptor> GetPropertyDescriptors(
			ref PropertyDependecyManager pdm, out string? modelValidatorName)
		{
			SortedDictionary<string, PropertyDescriptor> descs = new();

			foreach (var np in _notifiedProps)
			{
				var pd = np.PropertyDescriptor;

				descs[pd.PropertyName] = pd;

				foreach (var otherProp in pd.AlsoNotifyProperties)
				{
					pdm.AddDependecy(np.PropertyDescriptor.PropertyName, otherProp);
				}

				foreach (var otherProp in pd.PropertiesDependentOn)
				{
					pdm.AddDependecy(otherProp, np.PropertyDescriptor.PropertyName);
				}

				foreach (var npd in np.PropertyDescriptor.NestedProps)
				{
					descs[npd.PropertyName] = npd;

					pdm.AddDependecy(np.PropertyDescriptor.PropertyName, npd.PropertyName);

					foreach (var otherProp in npd.AlsoNotifyProperties)
					{
						pdm.AddDependecy(npd.PropertyName, otherProp);
					}
					foreach (var otherProp in npd.PropertiesDependentOn)
					{
						pdm.AddDependecy(otherProp, npd.PropertyName);
					}
				}
			}

			//now analyze properties for dependecies

			foreach (var prop in _dependsOn)
				foreach (var p in prop.Attribute.OtherProperties)
					pdm.AddDependecy(p, prop.PropertyName);

			//scan methods for validation methods and attach them to respective properties
			foreach (var pv in _propertyValidators)
			{
				var attrPropValidation = pv.Attribute;
				if (descs.ContainsKey(attrPropValidation.TargetProperty) == false)
					continue;

				var targetProp = descs[attrPropValidation.TargetProperty];

				if (pv.ParameterType != targetProp.TypeName)
					continue;

				targetProp.HasValidator = true;
				targetProp.ValidatorName = pv.MethodName;
			}


			if (_classModelValidator != null)
				modelValidatorName = _classModelValidator.MethodName;
			else
				modelValidatorName = null;

			return descs.Values;
		}
	}
}
