const monthlyLessonCount = 8;
const currency = new Intl.NumberFormat("uk-UA", { maximumFractionDigits: 2 });
export function monthlyCoursePrice(pricePerLesson: number) {
  return Math.round(pricePerLesson * monthlyLessonCount * 100) / 100;
}
export function CoursePrice({
  pricePerLesson,
  comparisonPrice,
  individual = false,
}: {
  pricePerLesson: number;
  comparisonPrice?: number;
  individual?: boolean;
}) {
  const current = monthlyCoursePrice(pricePerLesson);
  const reference = comparisonPrice
    ? monthlyCoursePrice(comparisonPrice)
    : null;
  return (
    <div className="monthly-price">
      <span className="monthly-price-label">
        Місяць із {monthlyLessonCount} занять
      </span>
      <div className="monthly-price-comparison">
        {!individual && reference !== null && reference > current && (
          <s
            className="comparison-price"
            aria-label={`8 індивідуальних занять: ${currency.format(reference)} гривень`}
            title="Вартість 8 індивідуальних занять"
          >
            {currency.format(reference)}
          </s>
        )}
        <div className="monthly-price-total">
          <strong>{currency.format(current)}</strong>
          <span>грн / місяць</span>
        </div>
      </div>
    </div>
  );
}
