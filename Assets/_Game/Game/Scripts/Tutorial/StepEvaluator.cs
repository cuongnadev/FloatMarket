using System;
using System.Collections.Generic;
using GheGame.Contracts.Tutorial;
using GheGame.Core;

namespace GheGame.Game.Tutorial
{
  public enum StepEvalTrigger
  {
    StrokeEnded = 0,
    ModeChanged = 1,
    PlayPressed = 2
  }

  public readonly struct StepEvalContext
  {
    public readonly StepEvalTrigger Trigger;
    public readonly Level Level;
    public readonly ITutorialGameplayAdapter PathDrawer;
    public readonly bool RetractedDuringStroke;
    public readonly EditToolMode ActiveMode;

    public StepEvalContext(
      StepEvalTrigger trigger,
      Level level,
      ITutorialGameplayAdapter pathDrawer,
      bool retractedDuringStroke,
      EditToolMode activeMode)
    {
      Trigger = trigger;
      Level = level;
      PathDrawer = pathDrawer;
      RetractedDuringStroke = retractedDuringStroke;
      ActiveMode = activeMode;
    }
  }

  public delegate bool StepConditionHandler(TutorialStepDto step, in StepEvalContext ctx);

  /// <summary>
  /// Strategy interface for verifying a data-driven tutorial completion condition.
  /// Register new event handlers via StepEvaluator.RegisterCondition without altering TutorialManager.
  /// </summary>
  public interface ITutorialStepCondition
  {
    bool IsSatisfied(TutorialStepDto step, in StepEvalContext ctx);
  }

  /// <summary>
  /// Strategy Registry evaluating step completion conditions against live gameplay state (B12).
  /// </summary>
  public sealed class StepEvaluator
  {
    private readonly Dictionary<string, ITutorialStepCondition> _conditions =
      new Dictionary<string, ITutorialStepCondition>(StringComparer.OrdinalIgnoreCase);

    private readonly Queue<Cell> _bfsQueue = new Queue<Cell>(32);
    private readonly HashSet<Cell> _bfsVisited = new HashSet<Cell>();

    public StepEvaluator()
    {
      RegisterDefaultConditions();
    }

    public void RegisterCondition(string eventName, ITutorialStepCondition condition)
    {
      if (!string.IsNullOrWhiteSpace(eventName) && condition != null)
      {
        _conditions[eventName.Trim()] = condition;
      }
    }

    public bool Evaluate(TutorialStepDto step, in StepEvalContext ctx)
    {
      if (step == null || !step.HasCompletion || ctx.Level == null || ctx.PathDrawer == null) return false;
      if (step.StepKind == TutorialStepKind.Info) return false;

      if (_conditions.TryGetValue(step.complete.@event, out ITutorialStepCondition cond))
      {
        return cond.IsSatisfied(step, in ctx);
      }
      return false;
    }

    private void RegisterDefaultConditions()
    {
      RegisterCondition("channel_drawn", new DelegateCondition((TutorialStepDto step, in StepEvalContext ctx) =>
      {
        if (ctx.Trigger != StepEvalTrigger.StrokeEnded) return false;
        int boatN = TutorialConfigLoader.TryParseBoatIndex(step.complete.from, out int parsed) ? parsed : 1;
        int minTiles = step.complete.min_tiles > 0 ? step.complete.min_tiles : 1;
        return ctx.PathDrawer.CountPlacedPiecesConnectedToBoat(boatN) >= minTiles;
      }));

      RegisterCondition("segment_retracted", new DelegateCondition((TutorialStepDto step, in StepEvalContext ctx) =>
        ctx.Trigger == StepEvalTrigger.StrokeEnded && ctx.RetractedDuringStroke));

      RegisterCondition("channel_connected", new DelegateCondition((TutorialStepDto step, in StepEvalContext ctx) =>
      {
        if (ctx.Trigger != StepEvalTrigger.StrokeEnded) return false;
        int boatN = TutorialConfigLoader.TryParseBoatIndex(step.complete.from, out int parsed) ? parsed : 1;
        return IsBoatConnectedToGoal(ctx.Level, ctx.PathDrawer, boatN);
      }));

      RegisterCondition("goal_connected_in_order", new DelegateCondition((TutorialStepDto step, in StepEvalContext ctx) =>
        ctx.Trigger == StepEvalTrigger.StrokeEnded && IsSimulationWinning(ctx.Level, ctx.PathDrawer)));

      RegisterCondition("solution_valid", new DelegateCondition((TutorialStepDto step, in StepEvalContext ctx) =>
        ctx.Trigger == StepEvalTrigger.StrokeEnded && IsSimulationWinning(ctx.Level, ctx.PathDrawer)));

      RegisterCondition("lanes_merged", new DelegateCondition((TutorialStepDto step, in StepEvalContext ctx) =>
      {
        if (ctx.Trigger != StepEvalTrigger.StrokeEnded) return false;
        int boatA = TutorialConfigLoader.TryParseBoatIndex(step.complete.a, out int pa) ? pa : 2;
        int boatB = TutorialConfigLoader.TryParseBoatIndex(step.complete.b, out int pb) ? pb : 1;
        return ctx.PathDrawer.AreBoatLanesMerged(boatA, boatB);
      }));

      RegisterCondition("anchor_slot_ready", new DelegateCondition((TutorialStepDto step, in StepEvalContext ctx) =>
        ctx.Trigger == StepEvalTrigger.StrokeEnded && ctx.PathDrawer.HasAnyValidAnchorCell()));

      RegisterCondition("mode_selected", new DelegateCondition((TutorialStepDto step, in StepEvalContext ctx) =>
      {
        if (ctx.Trigger != StepEvalTrigger.ModeChanged) return false;
        return Enum.TryParse(step.complete.mode, true, out EditToolMode targetMode) && ctx.ActiveMode == targetMode;
      }));

      RegisterCondition("anchor_placed", new DelegateCondition((TutorialStepDto step, in StepEvalContext ctx) =>
        ctx.Trigger == StepEvalTrigger.StrokeEnded &&
        !ctx.PathDrawer.LastEditWasClearAll &&
        ctx.PathDrawer.AnchorsUsed > 0));

      RegisterCondition("play_pressed", new DelegateCondition((TutorialStepDto step, in StepEvalContext ctx) =>
        ctx.Trigger == StepEvalTrigger.PlayPressed &&
        step.StepKind == TutorialStepKind.Play &&
        ctx.PathDrawer.TotalUsed > 0));
    }

    private static bool IsSimulationWinning(Level level, ITutorialGameplayAdapter pathDrawer)
    {
      Placement placement = pathDrawer.BuildPlacement();
      RunResult result = Simulation.Run(level, placement);
      return result != null && result.Outcome == Outcome.Won;
    }

    private bool IsBoatConnectedToGoal(Level level, ITutorialGameplayAdapter pathDrawer, int boatN)
    {
      if ((level.Boats == null || level.Boats.Count <= 1) && IsSimulationWinning(level, pathDrawer))
      {
        return true;
      }

      BoatDef boat = TutorialTargetResolver.FindBoat(level, boatN);
      if (boat == null || level.Slots == null || level.Slots.Count == 0) return false;

      _bfsQueue.Clear();
      _bfsVisited.Clear();
      _bfsQueue.Enqueue(boat.Start);
      _bfsVisited.Add(boat.Start);

      while (_bfsQueue.Count > 0)
      {
        Cell cur = _bfsQueue.Dequeue();
        for (int i = 0; i < level.Slots.Count; i++)
        {
          if (level.Slots[i].Pos == cur) return true;
        }

        Dir[] sides = pathDrawer.GetEffectiveCellSides(level, cur);
        if (sides == null) continue;

        for (int i = 0; i < sides.Length; i++)
        {
          Dir d = sides[i];
          Cell nb = cur + d.Delta();
          if (!level.InBounds(nb) || _bfsVisited.Contains(nb)) continue;

          Dir[] nbSides = pathDrawer.GetEffectiveCellSides(level, nb);
          if (nbSides != null && HasSide(nbSides, d.Opp()))
          {
            _bfsVisited.Add(nb);
            _bfsQueue.Enqueue(nb);
          }
        }
      }

      return false;
    }

    private static bool HasSide(Dir[] sides, Dir dir)
    {
      for (int i = 0; i < sides.Length; i++)
      {
        if (sides[i] == dir) return true;
      }
      return false;
    }

    private sealed class DelegateCondition : ITutorialStepCondition
    {
      private readonly StepConditionHandler _handler;
      public DelegateCondition(StepConditionHandler handler) => _handler = handler;
      public bool IsSatisfied(TutorialStepDto step, in StepEvalContext ctx) => _handler(step, in ctx);
    }
  }
}
