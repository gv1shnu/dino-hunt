using System;
using System.Collections.Generic;

namespace DinoHunt.View
{
    /// <summary>
    /// What a person is taught in their first match: one thing at a time, and the next one once they have done it.
    /// Whoever does something later on the list plainly needs no telling about what comes before it. It only looks
    /// on; the match knows nothing of it.
    /// </summary>
    public sealed class Lesson
    {
        public const float ShowsDone = 0.9f, ShowsLast = 7f; // seconds

        private readonly struct Step
        {
            public readonly string Text;
            public readonly Func<bool> Done;
            public Step(string text, Func<bool> done) { Text = text; Done = done; }
        }

        private readonly List<Step> _steps = new List<Step>();
        private readonly string _last;
        private string _praised;
        private double _until = double.NegativeInfinity;

        /// <summary>How many things have been learned.</summary>
        public int Learned { get; private set; }
        public int Count => _steps.Count;
        public bool Finished => Learned >= Count;

        /// <param name="last">Said once at the end.</param>
        public Lesson(string last) => _last = last;

        /// <param name="done">Whether the person has done it, now or before.</param>
        public Lesson Add(string text, Func<bool> done) { _steps.Add(new Step(text, done)); return this; }

        /// <summary>What to show now, or nothing. Ask every frame.</summary>
        /// <param name="now">Seconds in the round.</param>
        public string Say(double now)
        {
            for (int i = Count - 1; i >= Learned; i--)
            {
                if (!_steps[i].Done()) continue;
                _praised = _steps[i].Text;
                Learned = i + 1;
                _until = now + (Finished ? ShowsLast : ShowsDone);
                break;
            }
            if (Finished) return now < _until ? _last : "";
            if (now < _until) return $"<color=#A8E08A>{_praised}</color>";
            return $"{_steps[Learned].Text}\n<size=14><color=#C8CCC8>{Learned + 1} of {Count}</color></size>";
        }
    }
}
