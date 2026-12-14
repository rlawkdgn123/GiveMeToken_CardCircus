using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Game.Core.Dice
{
    public sealed class SixSidedDie
    {
        public const int FaceCount = 6;

        public IReadOnlyList<BigInteger> Faces { get; }
        public BigInteger Total { get; }
        public BigInteger this[int index] => Faces[index];

        public SixSidedDie(params BigInteger[] faces) : this((IEnumerable<BigInteger>)faces)
        {
        }

        public SixSidedDie(IEnumerable<int> faces)
            : this((faces ?? throw new ArgumentNullException(nameof(faces))).Select(face => new BigInteger(face)))
        {
        }

        public SixSidedDie(IEnumerable<BigInteger> faces)
        {
            if (faces == null)
                throw new ArgumentNullException(nameof(faces));

            var sortedFaces = faces.ToArray();
            if (sortedFaces.Length != FaceCount || sortedFaces.Any(face => face.Sign < 0))
                throw new ArgumentException("A die needs exactly six nonnegative faces.", nameof(faces));

            Array.Sort(sortedFaces);
            Faces = Array.AsReadOnly(sortedFaces);
            Total = sortedFaces.Aggregate(BigInteger.Zero, (sum, face) => sum + face);
        }

        public BigInteger Roll(Random random, Func<BigInteger, BigInteger> evaluate = null)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            BigInteger value = Faces[random.Next(FaceCount)];
            return evaluate == null ? value : evaluate(value);
        }
    }
}
