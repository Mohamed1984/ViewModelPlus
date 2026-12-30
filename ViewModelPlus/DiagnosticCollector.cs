using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace ViewModelPlus
{
    internal sealed class DiagnosticCollector
    {
        private readonly List<Diagnostic> _diagnostics = new();
        private Location? _currentLocation;

        public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

        public void Add(Diagnostic diagnostic)
        {
            if (diagnostic is null)
                throw new ArgumentNullException(nameof(diagnostic));

            _diagnostics.Add(diagnostic);
        }

        public void Add(Location? location, DiagnosticDescriptor descriptor, params object?[]? messageArgs)
        {
            if (descriptor is null)
                throw new ArgumentNullException(nameof(descriptor));

            _diagnostics.Add(Diagnostic.Create(descriptor, location ?? Location.None, messageArgs));
        }

        public void Add(DiagnosticDescriptor descriptor, params object?[]? messageArgs)
        {
            Add(_currentLocation, descriptor, messageArgs);
        }

        public void SetCurrentLocation(Location? location)
        {
            _currentLocation = location;
        }

        public IDisposable PushLocation(Location? location)
        {
            var previous = _currentLocation;
            _currentLocation = location;
            return new LocationScope(this, previous);
        }

        private sealed class LocationScope : IDisposable
        {
            private readonly DiagnosticCollector _collector;
            private readonly Location? _previous;
            private bool _disposed;

            public LocationScope(DiagnosticCollector collector, Location? previous)
            {
                _collector = collector;
                _previous = previous;
            }

            public void Dispose()
            {
                if (_disposed)
                    return;

                _collector._currentLocation = _previous;
                _disposed = true;
            }
        }
    }
}