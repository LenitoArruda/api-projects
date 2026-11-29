namespace ApiProjetos.Tests.Support
{
    public sealed class FixedTimeProvider : TimeProvider
    {
        public static readonly DateTimeOffset DefaultNow = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

        private readonly DateTimeOffset _utcNow;

        public FixedTimeProvider() : this(DefaultNow) { }

        public FixedTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
