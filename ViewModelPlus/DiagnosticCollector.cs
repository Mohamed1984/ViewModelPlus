using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Text;

namespace ViewModelPlus
{
	internal class DiagnosticCollector
	{
		public List<Diagnostic> Diagnostics { private set; get; } = new();

		public void Add(Diagnostic diagnostic)
		{
			Diagnostics.Add(diagnostic);
		}

		public void Add(Location loc, DiagnosticDescriptor descriptor)
		{
			var diag = Diagnostic.Create(descriptor, loc);
			Diagnostics.Add(diag);
		}

		public void SetCurrentLocation(Location? loc)
		{
			_currentLocation = loc;
		}
		public void Add(DiagnosticDescriptor descriptor)
		{
			var diag = Diagnostic.Create(descriptor, _currentLocation ?? Location.None);
			Diagnostics.Add(diag);
		}


		private Location? _currentLocation = null;
	}
}
