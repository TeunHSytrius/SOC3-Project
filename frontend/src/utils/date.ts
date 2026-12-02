// Local calendar date (yyyy-mm-dd) as the user sees it, so it can be compared
// with the value of an <input type="date">.
export function localDate(value: string): string {
  const date = new Date(value);
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');

  return `${year}-${month}-${day}`;
}
