namespace CursedBongo.Core
{
    /// <summary>Spots a typed code: its letters in order, case-insensitive, with at most maxGap seconds between them.</summary>
    public sealed class KeySequence
    {
        private readonly string _code;
        private readonly float _maxGap;
        private int _next;
        private float _last;

        public KeySequence(string code, float maxGapSeconds) { _code = code.ToLowerInvariant(); _maxGap = maxGapSeconds; }

        /// <summary>True exactly when this key completes the code.</summary>
        public bool Feed(char key, float now)
        {
            char k = char.ToLowerInvariant(key);
            if (_next > 0 && now - _last > _maxGap) _next = 0;
            if (k != _code[_next]) _next = k == _code[0] ? 1 : 0;
            else _next++;
            _last = now;
            if (_next < _code.Length) return false;
            _next = 0;
            return true;
        }
    }
}
