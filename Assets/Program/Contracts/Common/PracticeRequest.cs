using System;

namespace Hackathon26Win07.Contracts.Common
{
    // Single-use route, scoped to this application instance. Never persisted.
    public sealed class PracticeRequest
    {
        readonly Action validate;
        readonly Action onCancel;
        long nextToken;
        long activeToken;

        public bool Pending => activeToken != 0;

        public PracticeRequest(Action validate) : this(validate, null) { }

        public PracticeRequest(Action validate, Action onCancel)
        {
            this.validate = validate ?? throw new ArgumentNullException(nameof(validate));
            this.onCancel = onCancel;
        }

        public long Reserve()
        {
            if (activeToken != 0) throw new InvalidOperationException("Practice request is already reserved.");
            validate();
            activeToken = ++nextToken;
            return activeToken;
        }

        public bool TryConsume()
        {
            if (activeToken == 0) return false;
            activeToken = 0;
            return true;
        }

        public bool Cancel(long token)
        {
            if (token == 0 || activeToken != token) return false;
            activeToken = 0;
            onCancel?.Invoke();
            return true;
        }

        public void Cancel()
        {
            if (activeToken == 0) return;
            activeToken = 0;
            onCancel?.Invoke();
        }
    }
}
