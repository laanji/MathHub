const monthlyLessonCount = 8;
const currency = new Intl.NumberFormat("uk-UA", {
  maximumFractionDigits: 2,
});

export function monthlyCoursePrice(pricePerLesson: number) {
  return Math.round(pricePerLesson * monthlyLessonCount * 100) / 100;
}

export function CoursePrice({ pricePerLesson }: { pricePerLesson: number }) {
  return (
    <div className="monthly-price">
      <span className="monthly-price-label">
        Місяць із {monthlyLessonCount} занять
      </span>
      <div className="monthly-price-total">
        <strong>{currency.format(monthlyCoursePrice(pricePerLesson))}</strong>
        <span>грн / місяць</span>
      </div>
    </div>
  );
}
