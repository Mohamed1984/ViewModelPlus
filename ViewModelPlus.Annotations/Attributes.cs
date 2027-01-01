

using System.Data.Common;

namespace ViewModelPlus
{
	[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
	public sealed class AlsoNotifyAttribute : Attribute, IEquatable<AlsoNotifyAttribute>
	{
		public AlsoNotifyAttribute(string otherProperty, params string[] otherProperties)
		{
			List<string> others = new List<string>();
			others.Add(otherProperty);
			foreach (var p in otherProperties)
				others.Add(p);
			OtherProperties = others.ToArray();
		}

		public string[] OtherProperties { private set; get; }

		public bool Equals(AlsoNotifyAttribute other)
		{
			if (OtherProperties.Length != other.OtherProperties.Length)
				return false;
			for (int i = 0; i < OtherProperties.Length; i++)
				if (OtherProperties[i] != other.OtherProperties[i])
					return false;
			return true;
		}

		public override bool Equals(object obj)
		{
			if (obj is AlsoNotifyAttribute a)
				return Equals(a);
			else
				return false;
		}

		public override int GetHashCode()
		{
			long code = 0;

			var multiplier = 1;

			foreach (var p in OtherProperties)
			{
				code += p.GetHashCode() * multiplier;
				multiplier *= 255;
			}
			return code.GetHashCode();
		}

		public static bool operator ==(AlsoNotifyAttribute This, AlsoNotifyAttribute other)
		{
			return This.Equals(other);
		}
		public static bool operator !=(AlsoNotifyAttribute This, AlsoNotifyAttribute other)
		{
			return !This.Equals(other);
		}
	}

	[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false)]
	public sealed class DependsOnAttribute : Attribute, IEquatable<DependsOnAttribute>
	{
		public DependsOnAttribute(string dependentProp, params string[] dependentProps)
		{
			List<string> deps = new List<string>();
			deps.Add(dependentProp);
			deps.AddRange(dependentProps);
			OtherProperties = deps.ToArray();
		}
		public string[] OtherProperties { private set; get; }

		public bool Equals(DependsOnAttribute other)
		{
			if (OtherProperties.Length != other.OtherProperties.Length)
				return false;
			for (int i = 0; i < OtherProperties.Length; i++)
				if (OtherProperties[i] != other.OtherProperties[i])
					return false;
			return true;
		}

		public override bool Equals(object obj)
		{
			if (obj is DependsOnAttribute a)
				return Equals(a);
			else
				return false;
		}

		public override int GetHashCode()
		{
			long code = 0;

			var multiplier = 1;

			foreach (var p in OtherProperties)
			{
				code += p.GetHashCode() * multiplier;
				multiplier *= 255;
			}
			return code.GetHashCode();
		}

		public static bool operator ==(DependsOnAttribute This, DependsOnAttribute other)
		{
			return This.Equals(other);
		}
		public static bool operator !=(DependsOnAttribute This, DependsOnAttribute other)
		{
			return !This.Equals(other);
		}
	}

	[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
	public sealed class ExtendViewModelAttribute : Attribute, IEquatable<ExtendViewModelAttribute>
	{
		public bool Validate { set; get; } = true;

		public bool GenerateUnifiedBusyFlag { set; get; } = true;

		public bool GeneratePropertyLabels { set; get; } = true;

		public bool GeneratePropertyDescriptions { set; get; } = true;

		public bool HandleAsyncTaskExceptions { set; get; } = true;

		public bool GenerateUnifiedAsyncTaskExceptionProperty { set; get; } = true;

		/// <summary>
		/// Assumes the data model to be validated starts with the state of an empty
		/// form, i.e. all properties are empty. 
		/// In this state, properties are initially considered valid till first change.
		/// Form validation is computed based on actual property values
		/// </summary>
		public bool EmptyFormInitialValidationState { set; get; } = false;

		public bool Equals(ExtendViewModelAttribute other)
		{
			return Validate == other.Validate
				&& GenerateUnifiedBusyFlag == other.GenerateUnifiedBusyFlag
				&& GeneratePropertyLabels == other.GeneratePropertyLabels
				&& GeneratePropertyDescriptions == other.GeneratePropertyDescriptions
				&& HandleAsyncTaskExceptions == other.HandleAsyncTaskExceptions
				&& GenerateUnifiedAsyncTaskExceptionProperty == other.GenerateUnifiedAsyncTaskExceptionProperty
				&& EmptyFormInitialValidationState == other.EmptyFormInitialValidationState;
		}

		public override bool Equals(object obj)
		{
			if (obj is ExtendViewModelAttribute a)
				return Equals(a);
			else
				return false;
		}
		public override int GetHashCode()
		{
			return (Validate, GenerateUnifiedBusyFlag, GeneratePropertyLabels, GeneratePropertyDescriptions, GeneratePropertyDescriptions
				, HandleAsyncTaskExceptions, EmptyFormInitialValidationState, GenerateUnifiedBusyFlag).GetHashCode();
		}

		public static bool operator ==(ExtendViewModelAttribute This, ExtendViewModelAttribute other)
		{
			return This.Equals(other);
		}
		public static bool operator !=(ExtendViewModelAttribute This, ExtendViewModelAttribute other)
		{
			return !This.Equals(other);
		}
	}



	[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
	public sealed class NotifyPropertyAttribute : Attribute, IEquatable<NotifyPropertyAttribute>
	{
		public bool PrivateSetter { set; get; } = false;

		//public bool InitialValidationStateIsValid { set; get; } = true;

		public bool Equals(NotifyPropertyAttribute other)
		{
			return PrivateSetter == other.PrivateSetter;
				//InitialValidationStateIsValid == other.InitialValidationStateIsValid;
		}
		public override bool Equals(object obj)
		{
			if (obj is NotifyPropertyAttribute a)
				return Equals(a);
			else
				return false;
		}
		public override int GetHashCode()
		{
			//int uniqueValue = (PrivateSetter ? 1 : 0) +
			//	2 * (InitialValidationStateIsValid ? 1 : 0);

			//return uniqueValue.GetHashCode();
			return PrivateSetter.GetHashCode();
		}

		public static bool operator ==(NotifyPropertyAttribute This, NotifyPropertyAttribute other)
		{
			return This.Equals(other);
		}
		public static bool operator !=(NotifyPropertyAttribute This, NotifyPropertyAttribute other)
		{
			return !This.Equals(other);
		}
	}

	[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
	public sealed class NotifyNestedPropertyAttribute : Attribute, IEquatable<NotifyNestedPropertyAttribute>
	{
		public NotifyNestedPropertyAttribute(string propertyName, string path)
		{
			PropertyName = propertyName;
			Path = path;
		}
		public NotifyNestedPropertyAttribute(string propertyName)
		{
			PropertyName = propertyName;
			Path = propertyName;
		}
		public string PropertyName { private set; get; }
		public string Path { private set; get; }
		public string[] DependsOn { set; get; } = new string[0];
		public string[] AlsoNotify { set; get; } = new string[0];

		public bool Equals(NotifyNestedPropertyAttribute other)
		{
			if (PropertyName != other.PropertyName || Path != other.Path)
				return false;
			if (DependsOn.Length != other.DependsOn.Length)
				return false;
			if (AlsoNotify.Length != other.AlsoNotify.Length)
				return false;
			for (int i = 0; i < DependsOn.Length; i++)
				if (DependsOn[i] != other.DependsOn[i])
					return false;
			for (int i = 0; i < AlsoNotify.Length; i++)
				if (AlsoNotify[i] != other.AlsoNotify[i])
					return false;
			return true;
		}

		public override bool Equals(object obj)
		{
			if (obj is NotifyNestedPropertyAttribute a)
				return Equals(a);
			else
				return false;
		}
		public override int GetHashCode()
		{
			return (PropertyName, DependsOn.Length, AlsoNotify.Length).GetHashCode();
		}
		public static bool operator ==(NotifyNestedPropertyAttribute This, NotifyNestedPropertyAttribute other)
		{
			return This.Equals(other);
		}
		public static bool operator !=(NotifyNestedPropertyAttribute This, NotifyNestedPropertyAttribute other)
		{
			return !This.Equals(other);
		}
	}

	[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
	public sealed class NotifyTaskAttribute : Attribute, IEquatable<NotifyTaskAttribute>
	{
		public bool Equals(NotifyTaskAttribute other) => true;

		public override bool Equals(object obj)
		{
			if (obj is NotifyTaskAttribute a)
				return Equals(a);
			else
				return false;
		}
		public override int GetHashCode()
		{
			return 0;
		}

		public static bool operator ==(NotifyTaskAttribute This, NotifyTaskAttribute other)
		{
			return This.Equals(other);
		}
		public static bool operator !=(NotifyTaskAttribute This, NotifyTaskAttribute other)
		{
			return !This.Equals(other);
		}
	}

	[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
	public sealed class NotifyExceptionsAttribute : Attribute, IEquatable<NotifyExceptionsAttribute>
	{
		public bool Equals(NotifyExceptionsAttribute other) => true;

		public override bool Equals(object obj)
		{
			if (obj is NotifyExceptionsAttribute a)
				return Equals(a);
			else
				return false;
		}

		public override int GetHashCode() => 0;

		public static bool operator ==(NotifyExceptionsAttribute This, NotifyExceptionsAttribute other)
		{
			return This.Equals(other);
		}

		public static bool operator !=(NotifyExceptionsAttribute This, NotifyExceptionsAttribute other)
		{
			return !This.Equals(other);
		}
	}

	[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
	public sealed class PropertyValidatorAttribute : Attribute, IEquatable<PropertyValidatorAttribute>
	{
		public PropertyValidatorAttribute(string targetProperty)
		{
			TargetProperty = targetProperty;
		}

		public string TargetProperty { private set; get; }

		public bool Equals(PropertyValidatorAttribute other)
		{
			return TargetProperty == other.TargetProperty;
		}
		public override bool Equals(object obj)
		{
			if (obj is PropertyValidatorAttribute a)
				return Equals(a);
			else
				return false;
		}
		public override int GetHashCode()
		{
			return TargetProperty.GetHashCode();
		}

		public static bool operator ==(PropertyValidatorAttribute This, PropertyValidatorAttribute other)
		{
			return This.Equals(other);
		}
		public static bool operator !=(PropertyValidatorAttribute This, PropertyValidatorAttribute other)
		{
			return !This.Equals(other);
		}
	}

	[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
	public sealed class ModelValidatorAttribute : Attribute, IEquatable<ModelValidatorAttribute>
	{
		public bool Equals(ModelValidatorAttribute other) => true;

		public override bool Equals(object obj)
		{
			if (obj is ModelValidatorAttribute a)
				return Equals(a);
			else
				return false;
		}
		public override int GetHashCode()
		{
			return 0;
		}
		public static bool operator ==(ModelValidatorAttribute This, ModelValidatorAttribute other)
		{
			return This.Equals(other);
		}
		public static bool operator !=(ModelValidatorAttribute This, ModelValidatorAttribute other)
		{
			return !This.Equals(other);
		}
	}
}
