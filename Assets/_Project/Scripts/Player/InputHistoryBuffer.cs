using System;

namespace QBLASTER.Player
{
    /// <summary>
    /// Fixed-capacity ring buffer of input frames (128 entries, Migration.md 3.1).
    /// Index 0 is the oldest stored frame; indices grow towards the newest.
    /// </summary>
    public sealed class InputHistoryBuffer
    {
        private readonly PlayerInputFrame[] _frames;
        private int _start;
        private int _count;

        public InputHistoryBuffer(int capacity)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            _frames = new PlayerInputFrame[capacity];
        }

        public int Capacity => _frames.Length;
        public int Count => _count;
        public int TotalAdded { get; private set; }

        public void Clear()
        {
            Array.Clear(_frames, 0, _frames.Length);
            _start = 0;
            _count = 0;
        }

        public void Add(PlayerInputFrame frame)
        {
            TotalAdded++;
            if (_count < _frames.Length)
            {
                _frames[(_start + _count) % _frames.Length] = frame;
                _count++;
                return;
            }

            // Buffer is full: overwrite the oldest entry and advance the head.
            _frames[_start] = frame;
            _start = (_start + 1) % _frames.Length;
        }

        /// <summary>0 = oldest stored frame, Count - 1 = newest.</summary>
        public PlayerInputFrame this[int indexFromOldest]
        {
            get
            {
                if (indexFromOldest < 0 || indexFromOldest >= _count)
                {
                    throw new ArgumentOutOfRangeException(nameof(indexFromOldest));
                }

                return _frames[(_start + indexFromOldest) % _frames.Length];
            }
        }

        public bool TryGetLatest(out PlayerInputFrame frame)
        {
            if (_count == 0)
            {
                frame = default;
                return false;
            }

            frame = _frames[(_start + _count - 1) % _frames.Length];
            return true;
        }

        public bool TryGetBySequence(int sequence, out PlayerInputFrame frame)
        {
            // Sequences grow monotonically, so a reverse scan finds the newest match first.
            for (int i = _count - 1; i >= 0; i--)
            {
                PlayerInputFrame candidate = this[i];
                if (candidate.Sequence == sequence)
                {
                    frame = candidate;
                    return true;
                }
            }

            frame = default;
            return false;
        }
    }
}
