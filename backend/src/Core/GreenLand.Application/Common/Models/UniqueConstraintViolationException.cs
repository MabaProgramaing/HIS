namespace GreenLand.Application.Common.Models;

/// <summary>
/// A write was refused because it would have duplicated a value the database keeps unique (HIS-224).
///
/// <para>
/// <b>What this replaces.</b> Nothing in HIS translated a unique violation: <c>23505</c>,
/// <c>UniqueViolation</c> and <c>PostgresException</c> had <b>zero</b> occurrences in <c>backend/src</c>
/// outside migrations, so a duplicate surfaced as a raw <c>DbUpdateException</c> and
/// <c>GlobalExceptionHandler</c> turned it into a 500. The only comment in the codebase on that path calls it
/// what it was — <i>"it silently 500'd/DbUpdateException'd"</i> (<c>EncounterConfiguration.cs:39</c>).
/// </para>
///
/// <para>
/// <b>An exception rather than a <c>Result</c>, deliberately.</b> It is raised inside
/// <c>SaveChangesAsync</c>, below every handler, where there is no <c>Result</c> to return — the same place
/// and the same shape as <see cref="Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException"/>, which
/// <c>GlobalExceptionHandler</c> already maps to a named 409. This joins it there rather than inventing a
/// second convention for the same kind of failure.
/// </para>
///
/// <para>
/// <b>It carries no column or constraint name</b>, and that is not laziness: the two providers report those
/// differently — PostgreSQL names the constraint, SQLite names the columns — so a field for it would be
/// populated inconsistently and read as though it were reliable. The original provider exception is kept as
/// <see cref="Exception.InnerException"/>, where it is logged in full.
/// </para>
/// </summary>
public sealed class UniqueConstraintViolationException(Exception innerException)
    : Exception("The value you entered is already in use.", innerException);
