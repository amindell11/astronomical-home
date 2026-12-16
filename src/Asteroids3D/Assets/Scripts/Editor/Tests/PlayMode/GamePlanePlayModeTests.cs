using NUnit.Framework;
using UnityEngine;
using Substrate;

namespace Tests.PlayMode
{

[Category("Core")]
public class GamePlanePlayModeTests
{
    [Test]
    public void Canonical_IsFrozenZFrameAtOrigin()
    {
        Assert.AreEqual(Vector3.zero, GamePlane.Origin);
        Assert.AreEqual(Vector3.forward, GamePlane.Normal);
        Assert.AreEqual(Vector3.up, GamePlane.Forward);
        Assert.AreEqual(Vector3.right, GamePlane.Right);
        Assert.AreEqual(RigidbodyConstraints.FreezePositionZ, GamePlane.PositionConstraint);
    }

    [Test]
    public void PointsAndDirections_RoundTripThroughThePlane()
    {
        var onPlane = new Vector2(2f, -7f);

        Assert.AreEqual(onPlane, GamePlane.WorldPointToPlane(GamePlane.PlanePointToWorld(onPlane)));
        Assert.AreEqual(onPlane, GamePlane.WorldDirToPlane(GamePlane.PlaneDirToWorld(onPlane)));
        Assert.AreEqual(new Vector3(6f, -2f, 0f), GamePlane.ProjectOntoPlane(new Vector3(6f, -2f, 4f)));
    }
}

} // namespace Tests.PlayMode
