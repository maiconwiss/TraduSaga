using System;

namespace TraduSaga.Processing
{
    internal sealed class DialogueAbsenceTracker
    {
        internal static readonly TimeSpan ConfirmationDelay = TimeSpan.FromMilliseconds(2000);

        private TimeSpan? _absenceStartedAt;
        private bool _absenceConfirmed;

        public bool ObserveNoDialogue(TimeSpan elapsed)
        {
            _absenceStartedAt ??= elapsed;
            if (_absenceConfirmed || elapsed - _absenceStartedAt.Value < ConfirmationDelay)
            {
                return false;
            }

            _absenceConfirmed = true;
            return true;
        }

        public bool ObserveDialogue()
        {
            var hadAbsence = _absenceStartedAt.HasValue;
            Reset();
            return hadAbsence;
        }

        public bool ObserveUnknown()
        {
            return ObserveDialogue();
        }

        private void Reset()
        {
            _absenceStartedAt = null;
            _absenceConfirmed = false;
        }
    }
}
