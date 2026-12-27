using System;
using Hackathon26Win07.Contracts.Common;
using NUnit.Framework;

namespace Hackathon26Win07.Infrastructure.Content.Tests
{
    public sealed class PracticeRequestTests
    {
        [Test]
        public void ReserveConsumesOnceAndCannotBeReused()
        {
            int validations = 0;
            var request = new PracticeRequest(() => validations++);

            Assert.That(request.Pending, Is.False);
            Assert.That(request.TryConsume(), Is.False);

            long token = request.Reserve();
            Assert.That(token, Is.GreaterThan(0));
            Assert.That(validations, Is.EqualTo(1));
            Assert.That(request.Pending, Is.True);
            Assert.That(() => request.Reserve(), Throws.InvalidOperationException);

            Assert.That(request.TryConsume(), Is.True);
            Assert.That(request.Pending, Is.False);
            Assert.That(request.TryConsume(), Is.False);
        }

        [Test]
        public void FailedValidationDoesNotLeaveRequestPending()
        {
            var request = new PracticeRequest(() => throw new FormatException("bad scenario"));

            Assert.Throws<FormatException>(() => request.Reserve());
            Assert.That(request.Pending, Is.False);
            Assert.That(request.TryConsume(), Is.False);
        }

        [Test]
        public void StaleTokenCannotCancelNewerReservation()
        {
            int cancellations = 0;
            var request = new PracticeRequest(() => { }, () => cancellations++);

            long first = request.Reserve();
            Assert.That(request.Cancel(0), Is.False);
            Assert.That(request.Pending, Is.True);

            Assert.That(request.Cancel(first), Is.True);
            Assert.That(request.Pending, Is.False);
            Assert.That(cancellations, Is.EqualTo(1));
            Assert.That(request.Cancel(first), Is.False);
            Assert.That(cancellations, Is.EqualTo(1));

            long second = request.Reserve();
            Assert.That(second, Is.GreaterThan(first));
            Assert.That(request.Cancel(first), Is.False);
            Assert.That(request.Pending, Is.True);
            Assert.That(cancellations, Is.EqualTo(1));

            Assert.That(request.Cancel(second), Is.True);
            Assert.That(request.Pending, Is.False);
            Assert.That(cancellations, Is.EqualTo(2));
        }

        [Test]
        public void UnconditionalCancelClearsActiveReservationOnce()
        {
            int cancellations = 0;
            var request = new PracticeRequest(() => { }, () => cancellations++);

            request.Cancel();
            Assert.That(cancellations, Is.Zero);

            request.Reserve();
            request.Cancel();
            Assert.That(request.Pending, Is.False);
            Assert.That(cancellations, Is.EqualTo(1));

            request.Cancel();
            Assert.That(cancellations, Is.EqualTo(1));
        }
    }
}
