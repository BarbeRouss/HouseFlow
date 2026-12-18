namespace HouseFlow.Application.Interfaces;

/// <summary>
/// « Today » for every status and due-date computation: a calendar date without time zone, taken from the
/// caller (the browser sends its local date as the <c>today</c> query parameter, see <see cref="BusinessDates"/>).
/// The backend has no business clock of its own: it applies the date it is given.
/// </summary>
public interface IBusinessDate
{
    DateOnly Today { get; }
}
