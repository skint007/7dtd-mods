using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// A train car standing in a yard or a siding (Config/blocks.xml, cgTrain*; the models are in
    /// Resources/CgTrains.unity3d, which Harmony/TrainGen builds). Each car wears its own look,
    /// the way a salvage car does (CarLook.cs): a railroad's livery or a plain paint out of the
    /// model's palette, how far gone the paint is, grime, dust, sun fade, a door off another car,
    /// broken windows, all rolled from where the car stands, so every client agrees without a word
    /// sent. Nothing is saved: the look is the place.
    /// </summary>
    [Preserve]
    public class TEFeatureCgTrainLook : TEFeatureAbs
    {
        private const int Salt = 77;

        /// <summary>The look's seed: rolled from the block's position (never 0).</summary>
        internal int LookSeed()
        {
            int seed = (int)(CarRolls.Bits(ToWorldPos(), Salt) & CarLook.Rolled);
            return seed == 0 ? 32 : seed;
        }

        public override void CopyFromInternal(TileEntityComposite _other)
        {
            // nothing kept: the look is where the car stands
        }

        public override void SetBlockEntityData(BlockEntityData _blockEntityData)
        {
            base.SetBlockEntityData(_blockEntityData);
            if (GameManager.IsDedicatedServer)
            {
                return;
            }

            Transform model = _blockEntityData?.transform;
            if (model != null)
            {
                CarPaint.Apply(model, LookSeed(), false);
            }
        }
    }
}
