#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using GheGame.Core;
using GheGame.Game.Tutorial;
using NUnit.Framework;
using UnityEngine;

namespace GheGame.Tests.EditMode
{
  [TestFixture]
  public class TutorialLogicTests
  {
    [Test]
    public void InputGate_LocksAndUnlocksActions_PerStepKind()
    {
      var gate = new InputGate();
      Assert.IsFalse(gate.Active);
      Assert.IsTrue(gate.CanPerform(TutorialAction.SystemNav));

      var infoStep = new TutorialStepDto { type = "info", next_button = true };
      gate.ConfigureStep(infoStep, resumedPlayOnEmptyBoard: false);
      Assert.IsTrue(gate.Active);
      Assert.IsTrue(gate.CanPerform(TutorialAction.Next));
      Assert.IsTrue(gate.CanPerform(TutorialAction.Skip));
      Assert.IsFalse(gate.CanPerform(TutorialAction.BoardDraw));
      Assert.IsFalse(gate.CanPerform(TutorialAction.Play));
      Assert.IsTrue(gate.BlocksShortcut(KeyCode.Space));

      var practiceStep = new TutorialStepDto { type = "practice", allowed = new List<string> { "boat_1" } };
      gate.ConfigureStep(practiceStep, resumedPlayOnEmptyBoard: false);
      Assert.IsTrue(gate.CanPerform(TutorialAction.BoardDraw));
      Assert.IsTrue(gate.CanPerform(TutorialAction.UndoReset));
      Assert.IsFalse(gate.CanPerform(TutorialAction.Hint));
      gate.UnlockHintBulbForCurrentStep();
      Assert.IsTrue(gate.CanPerform(TutorialAction.Hint));

      var playStep = new TutorialStepDto { type = "play" };
      gate.ConfigureStep(playStep, resumedPlayOnEmptyBoard: true);
      Assert.IsTrue(gate.CanPerform(TutorialAction.Play));
      Assert.IsTrue(gate.CanPerform(TutorialAction.BoardDraw));
      Assert.IsFalse(gate.BlocksShortcut(KeyCode.Space));

      gate.Clear();
      Assert.IsFalse(gate.Active);
    }

    [Test]
    public void TutorialMechanicDetector_ParsesLevelNumber()
    {
      Assert.AreEqual(1, TutorialMechanicDetector.ParseLevelNumber("w1-01"));
      Assert.AreEqual(6, TutorialMechanicDetector.ParseLevelNumber("w1-06"));
      Assert.AreEqual(19, TutorialMechanicDetector.ParseLevelNumber("w2-01"));
      Assert.AreEqual(1, TutorialMechanicDetector.ParseLevelNumber(string.Empty));
    }
  }
}
#endif
