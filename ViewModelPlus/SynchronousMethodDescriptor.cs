namespace ViewModelPlus
{
    internal sealed record SynchronousMethodDescriptor
    {
        public bool ReturnsVoid { get; set; }

        public string ReturnTypeName { get; set; } = "";

        public string OriginalMethodName { get; set; } = "";

        public string ModifiedMethodName { get; set; } = "";

        public string ParameterListDeclaration { get; set; } = "";

        public string ParameterList { get; set; } = "";

        public string GenericTypeParameterList { get; set; } = "";

        public string GenericConstraintClauses { get; set; } = "";

        public string OutParameterInitializers { get; set; } = "";
    }
}
