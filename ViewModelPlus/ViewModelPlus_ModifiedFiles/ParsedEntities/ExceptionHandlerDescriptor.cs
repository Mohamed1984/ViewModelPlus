using System;

namespace ViewModelPlus.ParsedEntities
{
	internal sealed record ExceptionHandlerDescriptor
	{
		public string OwnerFullClassName { get; set; } = "";

		public string NamespaceName { get; set; } = "";

		public string ExceptionTypeFullName { get; set; } = "";

		public int InheritanceDepth { get; set; }

		public bool HasOutMessage { get; set; }

		public bool IsFromGlobals { get; set; }

		public string GlobalsClassFullName { get; set; } = "";

		public string InvocationPrefix => IsFromGlobals ? GlobalsClassFullName + "." : "";
	}
}
