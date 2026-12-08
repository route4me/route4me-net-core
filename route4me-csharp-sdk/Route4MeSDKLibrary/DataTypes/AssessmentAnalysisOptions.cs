namespace Route4MeSDKLibrary.DataTypes
{
    /// <summary>Optional integer switches controlling which sections appear in an analysis response.</summary>
    public sealed class AssessmentAnalysisOptions
    {
        public long? ShowSavings { get; set; }
        public long? ShowBusinessSummary { get; set; }
        public long? ShowLocationAnalysisSummary { get; set; }
        public long? ShowLocationAnalysis { get; set; }
        public long? ShowDetailedRoutesAnalysis { get; set; }
    }
}
