namespace ViewModelPlus
{
    internal sealed record AsyncTaskDescriptor
    {
        public string? PureReturnTypeName { get; set; }

        public string OriginalMethodName { get; set; } = "";

        public string ModifiedMethodName { get; set; } = "";

        public string ParameterListDeclaration { get; set; } = "";

        public string ParameterList { get; set; } = "";
    }
}