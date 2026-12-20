namespace Hackathon26Win07.Contracts.Common
{
    // Single-use route, scoped to this application instance. Never persisted.
    public sealed class PracticeRequest
    {
        readonly System.Action validate;
        public bool Pending { get; set; }
        public PracticeRequest(System.Action validate) => this.validate = validate;
        public void Validate() => validate();
    }
}
