using System.Collections.Generic;

namespace PioneerPlanner.Models;

// A numerically valid candidate, not an exhaustive optimality or feeding-route certificate.
internal sealed record OptimizerBuild(MaterialAllocation Additional, OptimizerMag Mag,
    IReadOnlyList<string?> UnitSlots, IReadOnlyList<UnitProjection> Rows,
    int Capped, int AvailableCaps, int CandidatesChecked, int? RequiredMagForm = null);
