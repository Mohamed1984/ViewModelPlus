using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Text;



namespace ViewModelPlus
{
	internal sealed record AsyncTaskDescriptor
	{
		public string? PureReturnTypeName { set; get; }

		public string OriginalMethodName { set; get; }

		public string ModifiedMethodName { set; get; }

		public string ParameterListDeclaration { set; get; }

		public string ParameterList { set; get; }
	}
}
