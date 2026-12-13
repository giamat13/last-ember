# החלטות

כל החלטה שקיבלתי לבד, עם הסיבה. (ההחלטות הסגורות שלך נמצאות ב-`CLAUDE.md`.)

| תאריך | נושא | מה החלטתי | למה |
| --- | --- | --- | --- |
| 2026-12-06 | רציפות טקסטורות קרקע בין Chunks (#199) | לכל Terrain chunk נוצרים עותקים זמניים של TerrainLayer עם UV offset לפי מיקום העולם; העותקים מושמדים עם ה-chunk והשכבות המקוריות נשארות ללא שינוי | למנוע התחלה מחדש של הטקסטורה בכל גבול Chunk. |
| 2026-12-06 | זאבים בבוקר ויללות (#206) | להקות פעילות גם ביום; להקת הלילה נשארת עם הזריחה, ולהקת בוקר נוספת תופיע רק אם אין זאבים בסביבה. עם רדת הלילה להקת היום תעזוב ותגיע להקת לילה. יללות רקע: 0.35 לשעת משחק, לפחות שעה במשחק בין יללות, וסיכוי כפול בחורף. | זאבים פעילים גם ביום, בלי יללות רקע צפופות או רצופות. |
| 2026-12-06 | שמיים ושקיעה (#26, #30) | משאירים את ה־Skybox/Procedural הקיים; צבעי Sky Tint ו־Ground Color משתנים לפי השעה, וחשיפה ועובי האטמוספירה לפי גובה השמש. | משפרים את מראה כל כיפת השמיים תוך שימוש בתאורה וב־TimeSettings הקיימים, בלי Shader חדש או מערכת כוכבים/ירח כפולה. |
| 2026-11-26 | גרסת Unity | Unity 6000.3.29f1 (מה שכבר מותקן במחשב) | זו גרסה של Unity 6 שכבר מותקנת, לא צריך להוריד עוד אחת |
| 2026-11-26 | חיבור ל-Unity | התקנתי את Unity CLI (הכלי הרשמי של Unity) והפעלתי רישיון Personal חינמי | במחשב החדש לא היה רישיון ולא היה חיבור; אישרת להתקין |
| 2026-11-26 | מיקום הפרויקט | הפרויקט של Unity נמצא ישר בתיקייה `last-ember` (לא בתת-תיקייה) | פשוט יותר ל-git ולפתיחה |
| 2026-11-26 | שם בעלים ברישיון | GIAMAT13 | לפי ההוראות הכלליות שלך |
| 2026-11-26 | קולות באב-טיפוס | כל הצלילים (רוח, נהר, צעדים, אש, זאבים) נוצרים בקוד | אין צורך בקבצים מבחוץ ובבדיקת רישיונות בשלב הזה, ועדיין יש קול לכל פעולה. בשלב 3 יוחלפו בהקלטות CC0 |
| 2026-11-26 | בניית הסצנה | את הסצנות בונה סקריפט של Unity מתוך קוד (`Tools/Last Ember/Build Prototype`) | ככה אפשר לבנות מחדש בכל רגע, בלי לגעת ידנית, והכול שמור ב-git |
| 2026-11-26 | ספרייה של מסכים | הממשק בנוי עם uGUI + TextMeshPro | עובד טוב עם Localization ועם עברית מימין לשמאל |
| 2026-11-27 | עולם וסיפור (ההחלטה שלך) | עולם אינסופי שנוצר מעצמו כשהולכים, ושונה בכל משחק חדש. בלי סיפור ובלי משימות, רק חופש. המראה נשאר מציאותי, בלי קוביות | ביקשת "כמו מיינקראפט, רק החופש" |
| 2026-11-27 | חסימת Windows | כיבית את Smart App Control | הוא חסם את הכלי של Unity שבונה את הקוד |
| 2026-11-27 | איך העולם נבנה | העולם מחולק לריבועים של 128×128 מטר. ריבוע חדש נוצר ברקע כשמתקרבים, ומתווסף למסך קצת בכל פריים | ככה אין קפיצות ותקיעות גם במחשב חלש |
| 2026-11-27 | ריבועים שעזבת | ריבועים מאחוריך מוסתרים ונשמרים בזיכרון (עד 40). מקלות ואבנים שאספת לא חוזרים | הליכה אחורה מיידית, והעולם "זוכר" מה לקחת |
| 2026-11-27 | מים | כל הנהרות והאגמים באותו גובה מים | פשוט, מהיר, ונראה טבעי. נהרות עם מפלים יבואו בשלב 4 (הרים) |
| 2026-11-27 | דרכים של חיות | החיות יודעות לאן ללכת רק באזור של 240 מטר סביבך. חיות רחוקות יותר נעלמות ונוצרות מחדש | חוסך הרבה כוח מחשב, ורחוק מדי ממילא לא רואים |
| 2026-11-27 | ערפל | הערפל תמיד מספיק סמיך כדי להסתיר את קצה העולם שמצויר | אחרת רואים "קיר" בסוף טווח הראייה |
| 2026-11-27 | הודעות על המסך | השארתי רק רמזי הישרדות קצרים ("הלילה מתקרב, תצטרך אש") | זה לא סיפור ולא משימה, רק עוזר לשחקן חדש |
| 2026-11-27 | מודלים מבלנדר | כל המודלים נבנים בבלנדר על ידי סקריפטים (`Blender/tools/le_*.py`) ונשמרים כ-FBX. אפשר להריץ אותם שוב בכל רגע | ביקשת שהכול יהיה מבלנדר ועם הרבה פרטים. סקריפט = אפשר לשפר ולבנות מחדש בלי לעבוד ידנית |
| 2026-11-27 | פרטים בלי להכביד | כל מודל בונה קודם גרסה מפורטת מאוד, ואת הפרטים "אופים" לתמונות (צבע + תבליט) על מודל קל | נראה מפורט, אבל רץ מהר גם במחשב חלש |
| 2026-11-27 | ברק של חומרים | כמה חלק החומר שמור בערוץ השקיפות של תמונת הצבע (מוגבל ל-0.3 באבנים, 0.4 בקליפות) | חוסך תמונה לכל חומר, וככה אבנים ועצים לא נראים מבריקים כמו פלסטיק |
| 2026-11-27 | אבנים | 6 צורות שונות של סלעים, כל אחת עם טקסטורה משלה, מעורבבות בעולם | שלא כל האבנים ייראו אותו דבר |
| 2026-11-27 | עצים | 3 עצים מסוף עידן הקרח: אשוח, אורן וליבנה, שניים מכל סוג (גדול וצעיר). כל עץ: 3 רמות פירוט + "שלט" כפול מרחוק | אלה העצים שגדלו אז בצפון אירופה. 4 רמות = מעט משולשים מרחוק |
| 2026-11-27 | עלים ומחטים | ענף אמיתי עם כל מחט ועלה נבנה בבלנדר ונאפה לתמונה שקופה ("כרטיס"), והעץ בנוי ממאות כרטיסים כאלה | הדרך המקובלת במשחקים: נראה מלא ומפורט, ועולה מעט מאוד |
| 2026-11-27 | שיח וענפים יבשים | שיח אוכמניות (עם גרגרים שאפשר לקטוף) וערימת ענפים יבשים, שניהם מבלנדר עם 3 רמות פירוט | אוכמניות גדלו אז בצפון אירופה, וענפים יבשים הם מקור העצים הראשון למדורה |
| 2026-11-27 | חפצים ביד | מקל, אבן נהר, להב צור, חנית עם ראש צור ושרוך גידים, חופן אוכמניות, עור זאב, ובשר נא ומבושל. כולם מבלנדר. הצור "מסותת" באמת: כל משטח הוא שקע של מכה, עם רכסים חדים ביניהם | צור הוא האבן שבה השתמשו אז לכלים. ככה הכלים נראים כמו כלים אמיתיים מהתקופה |
| 2026-11-27 | פרווה | שערות העור מצוירות אחת-אחת בקוד (אלפי צרורות שיער) במקום "אפייה" | אפייה רגילה נראתה כמו לבד. ציור ישיר נראה כמו פרווה אמיתית ועולה אותו דבר במשחק |
| 2026-11-27 | בשר נא ומבושל | אותו מודל, שתי טקסטורות שונות | חוסך מקום, והבשר "משנה צבע" כשמבשלים אותו |
| 2026-11-26 | יום ולילה באב-טיפוס | יום משחק = 12 דקות אמיתיות (ניתן לשינוי בקובץ ההגדרות) | הפרומפט ביקש יום ולילה מהירים לבדיקה. הערך הרגיל (48 דק') שמור בהגדרות |
| 2026-11-27 | מדורה | מודל מבלנדר (אבנים, עצים חרוכים, אפר), להבות מ"דף אנימציה" של 16 תמונות, והדשא נעלם סביב המדורה | להבות "כדורים" נראו מזויפות. עכשיו הן מרצדות כמו אש אמיתית, בלי לפגוע בביצועים |
| 2026-11-27 | מדדים במסך | אייקונים במקום פסים: לבבות לבריאות, שוקיים לרעב, טיפות לצמא, להבות לחום, עקבות לכוח (רק כשהוא יורד). 10 בכל שורה, אפשר חצי אייקון | בקשת המשתמש: "כל אחד בהתאמה", תמיד מוצג |
| 2026-11-27 | הודעות | 4 סוגים במקום רשימה בצד: אירוע קצר מעל הסרגל, "אי אפשר" באדום ליד הכוונת (והכוונת רועדת), כותרת גדולה לערב/בוקר, ואזהרות דרך האייקונים עצמם (רועדים / משנים צבע) | כמו במשחקים מצליחים: המשחק "מראה" ולא כותב בצד |
| 2026-11-27 | חלונות | מסגרת מעוגלת כהה עם קו גחלת מתחת לכותרת, כפתורים "מוגבהים" שמתחממים לכתום במעבר עכבר, משבצות מעוגלות עם תמונות של החפצים. רעיונות (מלאכה) = כרטיס לכל מתכון עם תמונה של כל מרכיב ו"יש/צריך" | בקשת המשתמש שכל הממשק ייראה טוב. סגנון אחד לכל החלונות |
| מדי גוף | טבעות עגולות סביב אייקון (במקום שורת אייקונים כמו מיינקראפט), אדום ופעימה כשנמוך | המשתמש: השורות דומות מדי למיינקראפט |
| מסך עצירה | העולם נשאר נראה, הצללה משמאל, שם המשחק, יום/עונה/שעה, בחירות טקסט שנדלקות כגחלת | המשתמש ביקש לשפר |
| 2026-11-27 | דשא | גושי דשא תלת־ממדיים מ-Blender (כ-770 משולשים, 3 גושים + עלים בודדים), מצוירים ב-GPU instancing. כל עלה עשוי שני צדדים כדי שלא יהיה צד שחור. התמונה השטוחה נשארת גיבוי | המשתמש: הדשא נראה דו־ממדי מדי |
| 2026-11-27 | כלי עריכה של קוד | VS Code עם התוסף C# Dev Kit (`ms-dotnettools.csdevkit`). Unity מתחבר אליו דרך חבילת Visual Studio Editor שכבר בפרויקט | השלמת קוד ושגיאות בזמן כתיבה, בלי להתקין Visual Studio. החבר צריך להתקין את אותו תוסף |
| 2026-11-27 | פתיחה ראשונה של הפרויקט | Unity יוצר תיקיית `Library` ומוריד את כל החבילות בפעם הראשונה. זה לוקח כמה דקות. הפתיחה רצה במצב בלי חלון, לבדיקה | תיקיית `Library` נוצרת מתוך הקבצים, ולכן לא שומרים אותה ב-git |
| 2026-11-27 | Blender ותוסף ה-MCP | Blender 5.3 מותקן, ותוסף ה-MCP כבר במקומו. פתחתי את Blender כדי לבדוק את החיבור, והתוסף התחיל את השרת לבד. | כדי שאוכל לעבוד על המודלים בבלנדר |
| 2026-11-27 | README לחבר | הוספתי ל-README רשימת כלים, צעדי פתיחה וצעד להרצת הבדיקות. נשאר באנגלית, כמו שאר ה-README | החבר צריך לפתוח את הפרויקט לבד, וה-README הוא המקום הטבעי לזה |
| 2026-11-27 | עורך הקוד של Unity | בדקתי: Unity כבר מוגדר ל-VS Code (`Microsoft VS Code\Code.exe`). לא שיניתי כלום | סקריפטים נפתחים ב-VS Code בלחיצה כפולה. החבר צריך לבדוק את זה אצלו (צעד 5 ב-README) |
| 2026-11-27 | שינויים שיוניטי עשתה בייבוא | אחרי הייבוא 68 קבצי `.meta` של טקסטורות ו-`ProjectSettings.asset` קיבלו הגדרות ל-Android. רק תוספות, בלי לשנות תוכן. לא עשיתי commit לשינויים האלה, מחכה להחלטה | Unity כותבת את ההגדרות האלה כי מודול Android מותקן במחשב. אם נשמור אותם, עדיף בקומיט נפרד |
| 2026-11-28 | מקלות ואבנים | 1–5 מקלות סביב כל עץ ומעט בשטח פתוח; אבנים בכל מקום, צפופות ליד מים ובמדרונות. הם קיימים כחפצים רק עד 45 מטר מהשחקן, ולא חוסמים הליכה או בנייה | המשתמש: "שיהיה נפוץ כמו במציאות, בכל מקום", בלי לפגוע בביצועים |
| 2026-11-28 | סלעים קטנים | הסוג הקטן ביותר (עד כ-30 ס"מ) נאסף כאבן אחת. אבנים רגילות הוגדלו לכ-15–23 ס"מ ובהירות יותר | בקשת המשתמש (issue #3) |
| 2026-11-28 | מרדף אחרי ארנב | ארנב: 9.5 מ'/ש' למשך 5 שניות, אחר כך 4 מ'/ש'; הכוח חוזר ב-20 שניות ופרץ חדש אפשרי אחרי חצי מזה. השחקן: כ-15 שניות ריצה במקום 9. החושים של הארנב לא השתנו. זאבים לא מתעייפים | המשתמש אישר (issue #12). ארנב אמיתי מהיר מאדם רק בפרצים קצרים |
| 2026-11-28 | ענפים מעצים | לכל עץ 1–3 ענפים קטנים שאפשר לשבור (לחיצה ארוכה, 1.5 שניות), כל אחד נותן מקל. הגזע לא נשבר. העולם זוכר כמה נשברו | issue #10 |
| 2026-11-28 | שתייה | לחיצה ארוכה (1.2 שניות), והאפשרות מופיעה רק כשצמאים | issue #19 |
| 2026-11-28 | חיות במים | מפת ההליכה של החיות נבנית עם גובה קרקע מדויק, כך שבמים רדודים הן עומדות על הקרקעית | issue #17 |
| 2026-11-28 | שמירה | שמירה אחת, עם גיבוי של הקודמת. שומרים מתפריט העצירה, וממשיכים ב"Continue" בתפריט הראשי. משחק חדש או טעינה מקובץ מבקשים לחיצה שנייה לפני שמחליפים שמירה קיימת | פשוט, ואי אפשר "לאבד" שמירה בטעות |
| 2026-11-28 | שמירה אוטומטית (בקשת המשתמש) | כל 10 דקות אמיתיות (כמו בתכנון המקורי), ביציאה לתפריט או מהמשחק, ואחרי שקמים ממוות. הכתיבה מגיעה לדיסק לפני שהיא מחליפה את הקובץ, ואם הקובץ נפגם ממשיכים מהגיבוי. בזמן פיתוח השמירות נפרדות משלך | שקריסה או הפסקת חשמל לא ימחקו את ההתקדמות |
| 2026-11-28 | ייצוא וייבוא | קובץ `.ember` שנשמר איפה שתבחר. ייבוא מחליף את השמירה הנוכחית (הקודמת נשארת כגיבוי) ומתחיל לשחק מיד. קובץ פגום או מגרסה חדשה יותר נדחה | ביקשת שמירה שאפשר באמת לייצא ולייבא |
| 2026-11-28 | מה נשמר | זרע העולם, השעה, השחקן (מקום, מדדים, תיק, רעיונות), מה שאספת/שברת/קטפת, מבנים ומדורות, חפצים ושקים על הקרקע, וחיות קרובות | העולם עצמו נבנה מחדש מהזרע, ולכן הקובץ קטן |
| 2026-11-28 | אש (issue #15) | מי שעומד עד 0.9 מ' מהאש (מרחק אופקי) נשרף: 6 נקודות חיים בשנייה, והודעה "האש שורפת אותך. צא החוצה!" לא יותר מפעם ב-2 שניות. מחוץ לטווח אין נזק | בקשת המשתמש: לעמוד ישר על האש צריך לשרוף. הטווח קטן, כדי שהליכה רגילה ליד מדורה לא תכאב |
| 2026-11-28 | שיפועים (issue #22) | מהירות ההליכה תלויה בשיפוע בכיוון ההליכה. בעלייה היא יורדת ב-45% מהשיפוע (בשיפוע של 30° כ-26%). בירידה היא יורדת ב-35% מהשיפוע. לא יורדת מתחת ל-35%, והשינוי מחליק (4 לשנייה) | בקשת המשתמש: גם האטה בעלייה. בירידה ההאטה קטנה יותר, כי אדם נזהר בירידה תלולה |
| 2026-11-28 | שחייה (issue #5) | במים עמוקים מ-1.1 מ' ליד הרגליים שוחים. Space עולה (1.8 מ'/שנ'), Ctrl צולל (1.4 מ'/שנ'). בלי מקש הראש צף לפני המים ונשאר שם, כ-10 ס"מ מעל המים. בתוך המים אין כבידה | כך שחייה נראית כמו במציאות. הערכים נמצאים בקובץ ההגדרות (PlayerSettings). טביעה עוד לא נוספה |
| 2026-11-28 | מבט מתחת למים (issue #5) | כשהעיניים מתחת למים: ערפל כחול-ירוק צפוף (בערך 5 מ' של ראייה), שכבת צבע על כל המסך, כניסה ויציאה תוך 0.35 שנ', וסאונד מתעמעם (מסנן low-pass ב-700 הרץ). הממשק נשאר חד | "בדיוק כמו מתחת למים". הכול בקוד: שכבת הצבע נוצרת בזמן ריצה, בלי לשנות את הסצנה |
| 2026-11-28 | הפיכת ציר Y (issue #150) | רגישות עכבר הייתה כבר בהגדרות. נוסף מתג "היפוך ציר אנכי" (מבט למעלה = למטה), נשמר ב-PlayerPrefs "le.invertY", וזמין בתפריט הראשי ובתפריט העצירה | ההחלטה שלי: זה החסר העיקרי בבקרה. שאר הבקרות כבר קיימות |
| 2026-11-28 | מחווני סאונד (issue #149) | מחווני "אפקטים" (צעדים, נשימה, רעד מקור, קול מדורה) ו"אווירה" (רוח, לילה, נהר) נוספו לצד המחוון הכללי. הערכים נשמרים ב-PlayerPrefs "le.effects" ו-"le.ambience" | issue #149 |
| 2026-11-28 | זרע עולם במשחק חדש (issue #88) | בתפריט הראשי יש שדה "זרע העולם". מספר שלם נשאר כמו שהוא. טקסט אחר הופך למספר קבוע (אותו טקסט = אותו עולם). שדה ריק = עולם אקראי כרגיל. לעולם לא 0 | issue #88 |
| 2026-11-28 | עשב וחבל (בקשת המשתמש) | צמח חדש "עשב גבוה" באחו פתוח (וכמה ליד ההתחלה). לחיצה ארוכה של שנייה נותנת 2–3 עשבים, נשארים זיפים, והוא צומח אחרי 3 ימים. מתכון: 4 עשבים = חבל (5 שניות). לחבל אין עדיין שימוש | העשב הרגיל על הקרקע הוא רק קישוט, לכן צמח נפרד שרואים שאפשר לקטוף |
| 2026-11-28 | בוץ בגדות (בקשת המשתמש) | ערימות בוץ רק בגדת הנהר (0.5–3.5 מ' מהמים). לחיצה ארוכה (1.2 שניות) נותנת 1–2 גושים, אחרי 3 פעמים הערימה נגמרת וחוזרת אחרי יום. אין לבוץ שימוש בינתיים | לפי הבקשה |
| 2026-11-28 | דדליין לרעיון (בקשתך) | לכל מתכון זמן מרגע שהחומרים ביד. הזמן משתנה לפי ההתקדמות של השחקן, עם תקרה מקסימלית לכל מתכון שאסור לעבור. אם הזמן עבר בלי רעיון, הוא עולה מיד. הערכים נשמרים בנתוני המתכון | מבטיח שאף רעיון לא ייתקע, ועומד ביעד של יום-שלושה |
| 2026-11-28 | חפצים קרובים בתיק (בקשתך) | שני חפצים בתאים סמוכים נותנים סיכוי קטן בכל שנייה לרעיון החיבור ביניהם. זה בונוס, ולא דרך חובה | דרך נוספת לרעיון בלי ידע מוקדם. הדוגמה (אבן + חנית) לא קיימת במשחק |
| 2026-11-28 | רעיון המדורה קבוע (בקשתך) | רעיון המדורה, החנית והאבן החדה לא מוגרלים כלל. הם תמיד עולים אחרי הפעולה הנכונה | אי אפשר לשרוד על מזל |
| 2026-11-28 | קל להגיע לרעיון (בקשתך) | רעיון בסיסי נפתח בפעולה פשוטה אחת עם חפצים שביד. קור בלילה או רעב דוחפים לרעיון האש או הבישול, תמיד. יש לפחות 3 מקומות בעולם לכל רעיון בסיסי | הרעיונות היו קשים מדי למצוא |
| 2026-11-28 | רעיונות הישרדות ודאיים (בקשתך) | מדורה, חנית ואבן חדה עולים תמיד בפעולה הנכונה, בסשן הראשון, בלי מזל ובלי רמה. מזל ורעיונות נוספים הם בונוס בלבד | אי אפשר לשרוד על מזל. כל הסיכויים האחרים הם תוספת |
| 2026-11-28 | דרכים לרעיון (בקשתך) | לכל רעיון הרבה מסלולים קלים, וגם פעולות שנעשו בטעות יכולות לפתוח אותו. יש סיכוי קטן לרעיון גם בלי פעולה כלל, והוא גבוה יותר כשהשחקן לא פעיל (מנוחה, המתנה, ישיבה ליד האש, שינה). בשינה: הסיכוי בכל לילה הוא בסיס (5%) כפול מקום, איכות שינה והרעיון עצמו (הערכים בקובץ הגדרות, כשהמיטה תיבנה) | כדי שהשחקן לא יצטרך לדעת משחק מראש |
| 2026-11-28 | XP (ההחלטה שלך) | ביטלתי ב-`CLAUDE.md` את האיסור על XP. "בלי עץ כישורים" נשאר | ביקשת למחוק את האיסור |
| 2026-11-28 | עולמות שמורים | העשב והבוץ מפוזרים בנפרד משאר העצמים, כך שמשחק שמור נשאר כמו שהיה והם פשוט מופיעים בו | שמה שאספת לא "יחזור" או יזוז |
| 2026-11-29 | רמזים למדורה ולבישול (issue #157) | רק להחזיק את החומרים לא נותן את רעיון המדורה או הבישול. צריך לראות אש, ניצוץ, שפשוף מקל, לחבר חפצים, קור בלילה או רעב | שהרעיון יבוא מפעולה או מצורך, כמו שביקשת |
| 2026-11-29 | מתכון החנית (issue #160) | חנית דורשת מקל ישר וחוד חד. מקל ישר נופל מעצים, וגם שבירת ענף נותנת אותו לפעמים (10%) | לפי הבקשה |
| 2026-11-29 | פיריט | אבן חדשה לניצוצות, עם ברק מתכתי קל. היא מינרל טבעי, לא מתכת מעובדת | כדי שאפשר לזהות אותה |
| 2026-11-29 | תובנות | בישול, השחזה, סימני דרך וציור מופיעים ככרטיס ידע בלבד, בלי פעולה חדשה | הפעולות עצמן עוד לא קיימות |
| 2026-11-29 | גחלים במדורה (תיקון) | הגחלים במדורה אף פעם לא זהרו. תוקן, והם זוהרים גם בעץ הבוער שבעולם | באג ישן שהתגלה בבדיקה |
| 2026-11-29 | מקל אחד (בקשתך) | בוטל המקל הישר. יש רק מקל רגיל: חנית = מקל + אבן חדה, ומקלות עדיין נופלים מעצים. המדורה והחנית משתמשות באותו מקל | לפי הבקשה. מחליף את ההחלטה על מקל ישר |
| 2026-11-29 | בלי "Something catches your eye" (בקשתך) | ההודעה הכללית הוסרה. רק עין מאומנת מקבלת הודעה שמתארת מה היא רואה | לפי הבקשה |
| 2026-11-29 | בלי כפתור "Try with..." (בקשתך) | הכפתור והניסוי בתיק הוסרו. רעיונות עדיין באים מהחזקת חומרים, מחפצים בתאים סמוכים, ממה שרואים ועושים | לפי הבקשה |
| 2026-11-29 | מיומנויות עם מספרים ופסים (בקשתך) | הכלל "בלי מספרים ובלי פסים" מ-#156 בוטל למסך המיומנויות (#163). השאר של התצוגה עדיין בלי מספרים | לפי הבקשה, מחליף את הכלל מ-#156 |

| 2026-11-30 | מסך מיומנויות (#163) | חלון נפרד במקש K עם כל שבע המיומנויות, רמה מספרית ופס התקדמות. הנתונים נלקחים ממערכת המיומנויות הקיימת ונשמרים באותו קובץ שמירה | לראות התקדמות בלי להעמיס על ה-HUD. |
| 2026-11-30 | טביעה (#153) | 30 שניות אוויר, התאוששות 3 שניות אוויר לשנייה מחוץ למים, ו-5 נקודות חיים לשנייה אחרי שהאוויר נגמר; ערפל כחול-ירוק כשהאוויר נמוך | ערכים ניתנים לשינוי ב-SurvivalSettings. |
| 2026-11-30 | חיות ומים (#165) | כל המים, כולל רדודים, הם שטח אסור לחיות ב-NavMesh | החיות נשארות ביבשה. |

| 2026-11-30 | אינטראקציה מתחת למים (#167) | קרן האינטראקציה עוברת דרך מפעיל פני המים רק כדי למצוא חפץ אינטראקטיבי שקוע מאחוריו; אם אין כזה, המים נשארים יעד השתייה. גופים מוצקים עדיין חוסמים | כדי שחנית וחפצים שנפלו למים יציגו את פעולת האיסוף ולא את פעולת השתייה. |

| 2026-11-30 | ראייה בצמא (#47) | כשהצמא יורד מתחת לסף הנמוך, Gaussian Depth of Field מוסיף טשטוש עדין; הטווח והרדיוס מוגדרים ב-SurvivalSettings | להמחיש התייבשות בלי להחליף את מד הצמא. |
| 2026-11-30 | אוכל מקולקל (#48) | אוכל שפג תוקפו מקבל גוון ירוק-חום ברור בתיק ובסרגל המהיר, ובכרטיס הפריט נשארת תווית "Spoiled" | להבדיל אותו מיד ממזון שאפשר לאכול בבטחה. |
| 2026-11-30 | צעדים לפי קרקע (#57) | ארבעה צלילים: מים, עשב, אבן ושלג. שלג מזוהה באמצעות SurfaceTag.snow או TerrainLayer ששמו מכיל Snow; רעש השלג נוצר בקוד | המפה הנוכחית עדיין לא מייצרת שכבת שלג; החיבור מוכן למשטחי שלג כשיתווספו. |
| 2026-12-01 | Hazelnuts | Add a new hazel shrub at 3 plants per chunk, matching berry-bush density; harvest 2–5 hazelnuts, fruit only in summer/autumn, regrow after 2 game days. Use the supplied with-nuts and without-nuts models; author new Unity integration code. | User request; keep the new food as common as berry bushes and reuse the game's harvest/save behavior. |
| 2026-12-01 | Hazelnut appearance | Render every FBX submesh with the vertex-colour material, use two-sided faces, and apply a neutral darkening tint (70% white). | The single assigned material showed only branches; the source leaves use double-sided faces and the imported vertex colours were too pale in the game lighting. |
| 2026-12-02 | סוג בן אדם בתחילת משחק | בתפריט הראשי בוחרים בין Homo sapiens, ניאנדרטלי ודניסובן (לפי רצון המשתמש, אף שהניאנדרטלים נעלמו לפני כ-40 אלף שנה). ההבדלים: מהירות, משקל נשיאה, איבוד חום בקור, קצב רעב. הערכים בטבלה אחת ב-HumanType.cs. הבחירה נשמרת בקובץ השמירה; שמירה ישנה בלי השדה נטענת כ-Homo sapiens | סוג חדש = שורה בטבלה + שתי מחרוזות Loc. |
| 2026-12-02 | סוג בן אדם משנה גוף וכישורים | כל סוג משנה גם סיבולת (עלות ריצה והתאוששות), עמידות לנזק, מהירות ריפוי, רמת התחלה בכל כישור (K) וכמה XP עולה כל רמה (כפל; מתחת ל-1 = לומד מהר). Sapiens: ידיים, זריקה, ראייה, ריצה. ניאנדרטל: כוח ועמידות. דניסובן: ראייה, איסוף, ריפוי, ריאות. שמירה ישנה נטענת כ-Sapiens ו-XP לא יורד מתחת לרמת ההתחלה | נשאר 100 חיים לכולם (ה-HUD תלוי בזה); עמידות = פחות נזק | המשחק כבר שומר XP לכל כישור, ושמירה ישנה לא נשברת.


## Technology tree and hide covering (2026-12-02)
- The T screen uses a map-and-inspector layout: the tree stays on the left, selected technology details stay in a dedicated right panel, and status/progress are always visible.
- Hide covering is learned as an insight by holding a hide. The base wait is 30 game minutes; Perception reduces it linearly by up to 90% (3 game minutes at maximum Perception). Equipping a hide as a cover stays locked until that insight is discovered; removing a cover restored by an older save remains possible.

## Skills and Creativity (2026-12-02)
- K shows eight separate skills. Each has its own XP progression threshold and its own maximum level: Running 14 XP / 8 levels; Strength 22 / 6; Swimming 8 / 5; Throwing 12 / 7; Handwork 18 / 9; Gathering 10 / 10; Perception 26 / 4; Creativity 20 / 3.
- Discovering a recipe grants Creativity XP. Perception XP remains for noticing relevant clues, and Perception continues to influence idea timing; Creativity does not replace or control Perception.
- Skill XP remains saved by skill name. Older saves keep all existing skill XP; Creativity starts at zero in saves made before it existed.
- 2026-12-03 (#133) River fish by season: salmon autumn, grayling spring, pike summer, burbot winter, brown trout all year (rarer). Models built procedurally in Blender (Blender/tools/le_fish.py); the user's salmon GLB was replaced by a procedural salmon to match the realism of the others (build_salmon() still imports the GLB if wanted). Fish are not saved: the river refills from the season after loading. Kill within spear reach = fish goes straight into the bag; farther (thrown) = it floats at the surface. Raw fish fills 40% of cooked, 20% sickness, spoils in 1 day (cooked 2).
- 2026-12-03 (#133) Fish bend their body in a swimming wave (5 spine bones added to the fish mesh by the builder, driven in Fish.cs). Signs in the water: rings where a fish rises and, by species chance (salmon most, burbot never), a leap with a splash and sound. Smoking rack (5 sticks + 2 rope, idea after Cooking): raw fish hung on it next to a lit campfire (≤2.8 m) becomes smoked fish after 8 game hours; smoked fish weighs half, fills 90% of cooked, keeps 30 days. Rack contents are saved in new StructureSave fields (old saves load with an empty rack). Hung raw fish does not spoil while waiting (simplification).
- 2026-12-03 (#63) Bear = brown bear (Ursus arctos), not cave bear: cave bears were extinct ~24,000 years ago and ate mostly plants. Lone, at most one around; rarer in spring/summer, more in autumn (salmon run), none in winter (hibernating; a living bear out of sight leaves). Guards its space: within 16 m it stops and roars, closer than 8 m or staying past the warning it charges, strikes up to twice (35 damage), then backs off and stays calm 20 s. Hurt: fights back; below 25% health it flees. Will not charge a player standing by a lit fire. Autumn: walks to the river bank, catches salmon and leaves half-eaten raw salmon on the bank. Drops 12 raw meat + thick bear fur (new item, 7 kg; uses come later). The free cave from the issue waits for caves (phase 4).
- 2026-12-03 First-person hands: held items no longer float above the hand. The hand anchor sits in the hollow of the curled fingers, and each held model is centred on its own mesh there (HeldItemPose), so any model's pivot works; heldPosition is now a small nudge from the fist (old far default cleared by the builder). Arms rest a little higher and rolled slightly thumb-up. Arm motion turns about the elbow instead of the palm; swings, thrusts and throws pull back, strike fast and ease back (no sine); sway is a damped spring with rotation (left arm slightly slower), bob eases in and out with a small roll, and eating has small chews.
- 2026-12-03 (#133) Fish cruise ~0.35 m under the surface (FishDefinition.cruiseDepth) so they can be seen from the bank; scared fish dive to the bottom. River water made clearer (alpha 0.72 -> 0.5). Debug: spawn fish|salmon|trout|pike|grayling|burbot puts a school in the nearest deep enough water (up to 40 m).
- 2026-12-03 Smoking stays 8 game hours (= 16 real minutes; user first read it as real hours). Bears wander in more often: chance per 2 s check 0.015 (autumn 0.04), still at most one around and none in winter. Debug autocomplete also finds names that contain the typed text, and give lists the shown names (raw_salmon).
- 2026-12-03 Biomes: the existing land is split into 4 biomes (WorldNoise.BiomeAt): Mountains (mountain mask ≥ 0.5), River valley (≤ 45 m from a river's edge), then Forest or Steppe by a new ~2 km region noise. Shares over 12 km × 4 seeds ≈ Steppe 42-45%, Forest ~26%, Mountains ~12%, River valley ~15-19%: the mammoth steppe was the biggest landscape of late-glacial Eurasia, forest patchy. Heights are unchanged (old saves keep their land and buildings); only where trees, deadwood, fallen trees and tall grass grow changes: thick forest, a strip of trees along rivers, a few lone trees on the steppe. Debug: `biome` (where am I), `biome <name>` (distance, compass bearing and turn from your view), `biome <name> tp`, `tp <metres> [degrees from view | n/ne/e/...]` - same world, no new world.
- 2026-12-03 World generator rewritten around biomes (generator 2). Six biomes, each a BiomeDefinition asset (BIO_*): River (the water and ~9 m of bank), Steppe, Forest-steppe, Forest, Tundra, Mountains. The land is split into ~640 m regions (jittered grid with bent edges); each region gets a temperature, moisture and elevation (height cools it) and picks a biome whose climate fits, by weight. Neighbour rules per biome: cannot touch (always kept, e.g. Tundra never touches Forest; the loser becomes Steppe, which may touch anything), must touch one of (Forest-steppe beside Forest or Steppe, best effort), and river chance (Forest and Forest-steppe more likely where a river runs, Steppe a bit less). Land shape (hills, ridges, height) and everything on it (ground mix, grass, tree density and species, rocks, sticks, bushes, deadwood, fallen trees, tall grass, mud and nettle) come from the biome, blended over the borders. The tree cap per chunk now thins trees evenly (it used to stop half way and leave empty strips in forests). Old saves: the land changed, so the player, buildings, dropped items and bags are put on the new ground; picked branches, scratch marks and other per-chunk memory from older generators are dropped. Debug: `biome visual [on|off]` toggles border walls and the biome name next to CHEATS ON (only while on). `health|warmth|hunger|thirst <n>` adds (negative too), `... set <v>` sets; values may go above 100 and stay until spent.
- 2026-12-03 Everything follows the biome: each biome has its own grass colour (one grass layer per biome; at borders each tuft takes one biome's colour by its share, so colours blend), its tree species mix (blended over borders), and a chance for hares, wolves and bears to appear (brown bears mostly forest and river, rare on steppe and tundra; hares rare in mountains). Debug `human [kind]` shows or changes the kind of person mid-game: body, carry limit and learning speed change at once, skill XP is kept (levels follow the new learning speed). Saved like before (species field).
- 2026-12-03 (#98) Trail marks. Carving: holding a sharp stone (or knife), E on a tree opens a drawing screen (64×64 grid, mouse, Carve / Clear / Cancel); the drawing goes on the bark at the point looked at, facing out from the trunk. While holding a carving tool E carves instead of breaking a branch. One carving per side of a tree (a new one within 0.5 m on the same side replaces it). The game keeps running while you draw, so drawing costs real game time. Saved as `carvings` (packed bits, base64); dropped like scratch marks when the land changed. Stone pile (cairn): tier-1 idea, 5 stones, placed like a campfire, Blender model le_cairn.py (3.5k tris, 3 LODs).
- 2026-12-03 (#98 fixes) Carvings were hidden inside the trunk: tree colliders were thinner than the bark. Collider radii now match the bark's mean radius at eye height (Pine_A 0.36, Pine_B 0.24, Birch_A 0.17, Birch_B 0.125; spruce unchanged), which also stops the player clipping into trunks. Carvings are a patch bent around the trunk (at most 120° around, up to 0.3 m), saved with width and trunk radius. The stone pile stays a certain tier-1 idea (stones in the bag bring it in about 3 game minutes; user: it must be an idea and then in CRAFT). A stick is held upright like the torch; its grip point is computed from the stick's own centreline (0.25 m from its middle) because the curved stick is longer than the torch.
- 2026-12-03 (#98 more) Carvings follow the real bark: each tree prefab carries a BarkProfile (bark radius by angle and height, baked from the LOD0 bark triangles), and a carving is a 12×12 mesh wrapped onto it, saved as world points (old carvings fall back to the round patch).
- 2026-12-03 Stone shapes: Make on the stone pile opens a drawing grid (12×12); each square drawn is one stone, 0.28 m apart; nothing drawn makes the plain 5-stone pile. Needs as many stones as squares (Build is greyed out otherwise). Placed with the normal ghost (wheel rotates), each stone settles on the ground. Saved in StructureSave as `shape` + `shapeSize` (empty in old saves = plain pile). Chosen over a separate "stone shape" idea because the user expected the drawing when making the pile.
- 2026-12-03 Taking apart: hold X (1.5 s) on a stone pile, stone shape or fire pit (RecipeDefinition.canTakeApart). Gives the materials back: all stones; for a fire pit the stones plus only the sticks its fuel still covers. A burning fire or hot embers can't be taken apart. What doesn't fit in the bag drops on the ground.
- 2026-12-04 (#50, #55) Sleep: a Rest vital (user: yes to a tiredness bar). The world keeps running while asleep (Time.timeScale 40, physics steps x10) so it shows as a time-lapse (user). Wakes: small random chance in the night, danger, hunger/thirst/cold (user). Ideas on waking: fairly high chance (user) = 12% per possible idea, at most one. Only a bed (not passing out on the ground) saves and sets the respawn spot. Fur bed = 2 hide + 8 grass, no prerequisite. Branch shelter (#49) comes next, after the user tests sleep.
- 2026-12-04 Sleep depth is not random: it is computed every frame from the bed, cold, hunger, thirst, wetness, wounds and sleeping in the open (a burning fire within its fear radius or, later, a shelter removes that), with only 85-100% nightly luck. Body type moves it through warmth; Perception makes you a lighter sleeper in the open. The night's average depth is used for sleep ideas.
- 2026-12-04 (#49) Branch lean-to: leaves come with tree branches (user) and by chance from berry bushes (user). The shelter reuses the tree bark/foliage textures (no new bake). Its roof collider is on Ignore Raycast so a bed can be aimed at and placed under it; a shelter may be built over an existing bed. Warmth +5 °C plus up to +2 °C with the Hands skill (stuffing gaps), wind chill cancelled inside. Rain and snow protection comes with weather (#123, #126).
- 2026-12-04 Camp atmosphere (#122, #121, #92, #187-#191). Recorded sounds in `Resources/Audio/<name>/` replace the generated ones of that name (fire: PagDev CC0; far wolves: USFWS public domain). Far howls are ambience only (35 m away, random side, ~0.35/night hour, x2 in winter, louder with Perception); real packs still howl when they spawn. Breath shows below 5 °C air, faster when out of breath, drifts with the wind. Seat (#187): a stone seat (4 stones, the slab rock made seat-sized) because there is no log item before the axe (#105); facing a fire +4 °C (up to +6 °C with Hands), rest drains at 40%. Hands reaching to the fire are not animated yet. Fire light flicker and shadows (#189) already existed (shadows from Medium up), nothing new. Worn paths (#190): 2 m patches, 40 steps clear the grass and paint earth, 6 steps of wear heal a day; the grass only grows back when the land is rebuilt. Bones (#191): meat and fish leave a bone 60% of the time; for 3 days predators' smell range is x1.8 within 10 m of it, picking it up cleans it; the smell is not saved.
- 2026-12-04 Bog biome (user picked it) + flowers to pick (user). Bog: cool, wet lowland (moisture 0.62+, elevation <0.4), never touches mountains; new `flatten`/`flatHeight` on BiomeDefinition press the land to 0.2 m above the water so its bumps and hollows become tussocks and pools. Cattails (Typha latifolia) stand in still shallow water (-0.1..0.5 m) in bogs and a little by lakes; E digs 1-3 roots (food, hunger 7, keeps 4 days, regrow 5 days). Flowers, all Late-Glacial plants: yarrow (steppe/forest-steppe; chewed = +2 health), mountain avens / Dryas octopetala (tundra/mountains; no use yet), marsh marigold (bog/lake edge, poisonous raw so not food). Blooms only summer and autumn, regrow after 4 days. World generator 3 -> 4 (old saves move the player onto the new ground). Models: Blender/tools/le_bog.py.
- 2026-12-04 (#9) Real night sky (user: the real star map). 9,096 stars of the Yale Bright Star Catalogue, each moved by its own proper motion for 15,000 years (Arcturus ~9 deg), and the whole sky turned by precession to the Ice-Age pole (near Vega, not Polaris). Observer latitude 46 N (Ice-Age Europe south of the ice sheet; no location was set before). The game year maps to the sun's path (first day of spring = spring equinox), so each season shows its own (Ice-Age) constellations; the sun crosses the south at 12:00. Milky Way drawn procedurally along the real galactic plane with the dust rift. Moon: NASA-based map, the phase comes from its real place relative to the sun, it rises and sets (new moon = no moon at night). Drawn 2 deg wide (real 0.52) so it reads on screen. Moonlight now comes from the moon and needs it above the horizon, so animals' night sight and the night ambient follow the real moon (before: phase only). A bright moon hides faint stars and most of the Milky Way. Low: stars to magnitude 5.5, no twinkle. Obliquity kept constant (23.44 deg).
- 2026-12-04 (#129) Fog cuts animal sight: visibility = 3 / fog density (5% contrast), blended per animal (`fogSightFactor`: wolf 0.3 – trusts its nose, bear 0.6, hare 1). Uses the world fog only, never the graphics fog that hides the view distance, so quality level does not change what animals see. Normal fog (0.008–0.018) leaves sight alone (167+ m); it matters in thick fog (debug `fog set <n>`, weather #124 later). No player trait: crouching already cuts sight.
- 2026-12-04 Bog fishing (user): bog pools (still water in the Bog biome) hold only bog fish (pike, `livesInBogs`; summer only, like in lakes) and 70% of casts there bring up junk (`bogJunkChance`, else 25%). Bog junk bonus: mud, cattail root, leaves, grass; cattail root and leaves added to the base fishing list (0.3 / 0.5) so the bonus can raise them. No trait or skill moves `bogJunkChance` (the Gathering/fishing skills already act on bites and yield).
| 2026-12-04 | עלים כדלק (בקשתך) | עלים מוסיפים 4 דקות לאש. סדר ההאכלה: מה שבידך, אחרת מקל, אחרת הדלק החלש ביותר בתיק (עלים לפני סרפד יבש) | עלים נשרפים מהר; מקל נשאר הדלק הראשי |
| 2026-12-04 | עשב כדלק (בקשתך) | עשב גבוה מוסיף 3 דקות לאש (נשרף מהר יותר מעלים) | עשב יבש בוער מהר |
| 2026-12-04 | בוקר אחרי מוות (בקשתך) | אחרי מוות מתעוררים תמיד בבוקר הקרוב, שעה אחרי הזריחה (אחרי 4 השעות שנאבדות) | בקשת המשתמש |
| 2026-12-04 | מקל בוער יותר (בקשתך) | מקל מוסיף 120 דקות לאש במקום 60 | בקשת המשתמש |
| 2026-12-04 | זאב נושך חלש יותר (בקשתך) | נשיכת זאב מורידה 7 חיים במקום 12 | בקשת המשתמש |
| 2026-12-04 | אור מינימלי בלילה (בקשתך) | בלי ירח האור הסביבתי בלילה x5 (היה x0.35), בירח מלא x7. נכנס בהדרגה עם החשכה | בכל מסך רואים קצת בלילה |
| 2026-12-04 | תמונות למתכוני מבנים | כל מבנה (מדורה, מחסה, מיטה, ספסל, תלולית, מתקן עישון) מקבל תמונה מהמודל שלו במקום להבה | התמונה לא הייתה ברורה |
| 2026-12-04 | ממותה (בקשתך) | עדרים של 3-6 בערבה. רגועה, תוקפת כשפוגעים בה. 1500 חיים (כ-44 פגיעות חנית אבן): כמעט בלתי אפשרי לבד, לפי בחירתך, עד שיהיו שבט ומלכודות. שאר העדר בורח כשאחת נפגעת. שנהב: רק חומר גלם בינתיים | בחירת המשתמש + מסמך העיצוב |
| 2026-12-04 | עצי פרי ושיחי פרי (בקשתך) | 8 צמחים עם מודל לכל אחד: תפוח בר, אגס בר, דובדבן בר, חוזרר (עצים); שזיף בר, פטל, פטל שחור, תות שדה. פרי רק בעונה שלו (תפוח בסתיו, דובדבן ופטל בקיץ, תות באביב-קיץ, שזיף בר בסתיו ועד החורף). חוזרר חי מקלקל קצת את הבטן (‎-2 חיים, 15% בחילה), מבושל על האש בטוח ומשביע יותר | בקשת המשתמש + ריאליזם |
| 2026-12-04 | זמני קלקול של פירות | עונה במשחק היא 6 ימים, לכן "3 שבועות" הפכו לימי משחק: תפוח 12, אגס 8, חוזרר 10, שזיף בר 6, דובדבן 3, פטל ופטל שחור 2, תות 1 | שבועות אמיתיים ארוכים משנה שלמה במשחק |
| 2026-12-04 | עצי פרי לא משירים עלים בחורף | דילגתי בינתיים: גם הלבנים במשחק לא משירות | שומר על אחידות; אפשר להוסיף לכל העצים יחד |

## 2026-12-04 – Easier game overall (user request)
Tuning only, in the data assets (old saves get it too):
- Hunger, thirst, tiredness drain ×0.5; starvation/thirst/cold damage ×0.5; cold loss ×0.5, warming ×2, drying ×2.
- Healing while resting ×3, sleep restores ×1.5; stamina use ×0.5, regen ×1.5; breath ×2.
- Fall, fire, drowning, poison damage ×0.5; river-water sickness chance ×0.25.
- All animal attack damage ×0.5; bear and wolf see 30% less far and smell 40% less far.
- Winter −15→−9 °C, night −12→−7 °C; shelter +8 °C; fire reach 5→7 m.
- Carry 25→40 kg; walk +15%, sprint +10%; fish bite twice as fast; food spoils half as fast.
- Follow-up (user): animals back to their original values (damage, sight, smell). The rest made a bit harder again:
  drains and damage ×1.2, recovery ×0.83, winter and night 20% colder than the easy values.
- Follow-up (user): original was too hard, the easy pass too easy. Every changed value is now the midpoint between the two
  (animals stay at original).
- Follow-up (user): middle still too easy. Values now 75% original, 25% easy pass.

## 2026-12-04 – Ember carrier (#96)
- User: the hand drill stays as it is (6 s, always works). The ember carrier saves time and a stick; it is not required.
- Birch bark + tinder fungus (from birch trunks) → ember carrier. Filled at a burning fire (E), stays alive in the bag
  (unlike the torch), fades over a few game hours, goes out in deep water; fresh fungus extends it. E on a cold pit lights it at once.
- Rain will put it out faster once rain exists (#123).

## 2026-12-04 – Vision mushroom (fly agaric)
- Eating it: small health loss and a poisoning chance (existing system), then a vision that ramps up, holds, fades.
- Risk of fainting at the peak (frail bodies more), reward: maybe a new idea at the end (Creativity raises it). Ideas come only from recipes you could discover now, so it never skips tiers.
- On Low quality post effects turn on only during the vision, with Low's own look (no tone mapping/vignette/bloom).
- The vision is not saved (it lasts 3 real minutes).
- Reindeer bait with the same mushroom: issue #203; reindeer: issue #202.

## 2026-12-04 – Wild mushrooms you learn by eating
- User: many kinds, each with its own model; a real gamble (eat and hope), nothing unrealistic.
- Names come from the look until eaten; eating teaches the name. A deadly one is learned only when its poison starts (6 h later).
- Effects: food (hunger), sick (poison chance, small health loss), deadly (delayed, stronger, longer poison), vision (fly agaric and liberty cap).
- TAB: POISONOUS for all food; unknown mushrooms show "?".
- User: a mushroom you know is poisonous looks a little greener (memory colours how you see it).
- Fly agaric keeps flower index 3; new kinds come after it (the index is saved).
- What you know is saved (`tasted`); old saves start knowing nothing.

## 2026-12-05 – Online co-op (multiplayer)
- User asked for multiplayer, free, "decide everything yourself". Firebase alone is too slow for live movement and fights.
- Live play: Netcode for GameObjects 2.14 + Unity Multiplayer Services 2.5 (sessions over Relay, free tier). Unity Cloud project `last-ember` (org itafurstms5wlzf3), no card.
- Host = listen server (the player who opens the world). Trusted friends, so no anti-cheat server.
- Host a world from the world list: PRIVATE (code only) or PUBLIC (listed). "Play online" = code field + public list in one screen (user asked to merge them).
- A guest gets the world seed from the session, plays it without saving on their computer, and starts next to the host. The host's clock is sent to guests.
- No secrets in the EXE: only the public cloud project ID; players sign in anonymously (same computer = same player; `-coopProfile <name>` for a 2nd copy on one PC).
- Each player's avatar moves by owner-authority NetworkTransform. Placeholder body (capsule + head) until the human model exists.
- Next (user's plan): 4 world kinds = public/private x open-only-when-owner-is-on / always-open. Always-open = world saved in Firebase (project `last-ember-giamat13`, Spark/free); the first friend in runs it; when they leave it uploads and the strongest connected PC takes over.
- User also wants a character creator per world (what others see) and a third-person view key (changes the locked "first person" view: user's explicit request).

## 2026-12-05 – Characters
- Look chosen at the start of each world (man/woman, 0-4 hair styles, hair colour, skin, build, strength, age, African/Asian features). Saved in the world save (`SaveData.look`); a guest keeps their look for a friend's world on their own PC (PlayerPrefs by seed). Old saves: the creator asks once.
- Models: MakeHuman (MPFB, CC0) bodies in fur tunic and boots, 26.7k tris, shape keys for the sliders, Humanoid rig. One Idle and one Walk clip made in Blender (retargeted to both). Others see your look through a network variable (JSON, owner writes).
- V toggles a camera behind the player (hands hidden, stops before walls).

## 2026-12-05 Co-op fixes
- Always-open worlds dropped (user: too complex). Worlds of signed-in players still get cloud copies.
- Built/taken-apart structures are shared live through the host (CoopBuild). What is inside baskets, fires and racks is not shared live yet.
- Crouch on the body model is done in code (bent legs), with no extra animation clip.
- `afk` command: only the one running the world can use it. It hides their body while the world keeps running.
- Eyes, eyebrows and lashes are fitted to each body; the clear outer layer of the eye was removed.

## 2026-12-05 Hot spring and winter ice (#143)
- In winter all open water freezes (rivers, lakes and bogs, not only the river): you walk on the ice, no swimming, animals may cross it. Spring melts it.
- On ice you can still drink (you break the ice) and fish (a hole in the ice is assumed), so the winter burbot stays catchable.
- Nothing can be built on the ice (it melts in spring).
- Hot spring: about 1 chunk in 17 that has flat dry ground away from rivers. Small warm pool with rim stones and steam. You can drink there, and it warms you like a weak fire (no burning, animals are not afraid). Its water never freezes. It comes back from the seed, so nothing is saved.
- How much the spring warms you goes through the normal warmth system, so body type already changes it (same as a fire).
- Debug: `season <name>`, `hotspring` (go to the nearest one), `freeze on|off|auto`.
- Hitting the ice (blows add up, about 5 bare-hand punches) breaks a hole: you can fall in and swim there; leaving the hole under the ice puts you back on top. Holes freeze over after 8 game hours and are not saved. Shared online.
- In the hot spring the heat is +45 C over the whole pool (warm even on a winter night), less around the rim.
- Debug `hotspring` became `find <place> [tp]` (like `biome`); new special places and ruins go into it.

## 2026-12-05 Deep caves (#85, #128)
- Caves are part of the land: on hillsides (slope ≥ 10°), the tunnel runs up the slope into the hill. The terrain covers it (raised at most 4 m where the hill is thin), the ground in front is levelled, the ground around is bare rock, and the terrain has a hole only at the mouth. The tunnel itself (24 m, one bend, a hall at the end) is a rock mesh under the terrain with a short rock porch at the mouth.
- About 1 chunk in 7 tries for a cave; many spots fail the hillside test. Place found from the seed: old worlds get caves too.
- Dark: daylight fades to 1% over the first 12 m (sun, moon, ambient and fog scaled while the camera is inside). Only a torch or fire lights the hall.
- Warmth: a cave is a shelter, +8 °C instead of +5, no wind; the Hands skill bonus applies the same way.
- About a third of caves are a bear's winter den: a sleeping brown bear (not a cave bear, extinct by then) in the hall. It wakes within 4 m, or within 12 m when its senses notice you (sneaking helps), or when hurt. Killed: the den stays empty until next winter (saved as `emptyDens`).
- Debug: `find cave [tp]`.
- 2026-12-05 Reindeer, hunting and bone/antler tools (#82, #202, #203, #34, #152, #137, #107). Reindeer chosen as "the deer": the main game of the late Ice Age, and cows carry antlers too. Herds of 3-6 (chance per check 4%, 8% in autumn when they migrate; biome share Tundra/ForestSteppe 1, Steppe 0.8, Forest 0.6, River 0.5, Lake 0.4, Mountains 0.3, Bog 0.2). One animal keeps its head up and watches (notices at awareness 0.25); grazing ones notice only at 0.6, one eating bait at 0.85. When one notices, it snorts and the whole herd runs, fanning out. Health 90 (4-5 wooden spear hits), always flees, run 12 m/s. A hit makes it bleed (3 s per damage point, 0.8 health/s): blood drops every 1.6 m, it slows to 45% at no health and may die later. Blood drops last 3 min (+75% at full Perception), pooled (80), not saved. Bait: a fly agaric dropped on the ground draws reindeer within 60 m; eating takes 20 s. Loot: 8 meat, 2 hides, 2 bones, and 2 antlers only in autumn/winter (shed in spring, in velvet in summer). In spring half the reindeer shed an antler on the ground while you are near. Butchering any animal is faster with the Gathering skill. Tools: bone awl (bone + sharp stone), bone needle (bone, sharp stone + awl to bore the eye; for clothes later, #43), antler pick (antler + stick + rope; blows on ice count x2.5). Debug: `spawn reindeer`, `find reindeer [tp]`, `find antler [tp]`. Shed antlers come only from living reindeer, not from world generation (simplification).

- 2026-12-08 Learn Ember redesign: one centred card with a full-screen result panel; missed question patterns return until solved first-try twice; streak, sparks, levels and a 15% lucky bonus. Stored in PlayerPrefs (old solved counts kept). These numbers are not tied to human type or skills: they measure the player, not the character.

- 2026-12-12 Gamepad (#95): in menus the left stick moves the mouse pointer and A clicks (one path covers every screen), right stick scrolls, B closes. LB/RB cycle the hotbar and rotate buildings, D-pad left/right open technology/skills. Key hints switch to pad buttons after pad use. Typing fields (world name, Learn Ember answers, console) still need a keyboard.

- 2026-12-12 Animal health bars (user asked; exception to "no floating markers"): every living land animal in line of sight within 30 m (+50% at full Perception). Fish have none. Co-op guests get the health from the host.

## 2026-12-12 Stone axe, sinew, logs (#37, #40, #105, #112)
- Axe (user): short reach (1.6 m), big damage (48), not throwable, slow (1.3 s), 1.5x stamina. Chosen: 1.8 kg, durability 90, ice x1.5.
- Felling: 6-20 blows and 1-6 logs by trunk radius; a blow counts for carry strength of the kind of person x Strength skill. Half-cut trunks heal on reload.
- Logs 4 kg, stack 3, burn 8 game hours. Felled trees are saved per chunk by tree id; no stump.

- 2026-12-12: the stone axe can be thrown only with the Throwing skill at 100% (speed 16 vs spear 24, 1.5x stamina, tumbles in the air).
- 2026-12-12 (user), traps #69: a mammoth that falls into the covered pit is stuck and hurt, not dead; the player finishes it with spears.
- 2026-12-12 (user), traps #69: the pit is dug with a digging stick (long, tiring), not bare hands. Snare first, pit second.
- 2026-12-12 (user): Learn Ember and auto update are labelled BETA. Auto update runs from the main menu (Windows build): downloads the latest GitHub release, checks its SHA-256, restarts; "Not now" skips. Every release must raise bundleVersion to the tag number.

## 2026-12-12 Always-open worlds back (user: free for everyone, no setup, Firebase)
- No server: the world lives in Firestore (Spark, free). Whoever opens it first runs it (claim with an updateTime precondition, so only one wins); the others join that player's Relay game. Heartbeat every 30 s; after 3 missed beats anyone may take over.
- The runner uploads every 5 min and when leaving (before friends are dropped); dropped friends go back in by themselves after a random 0.5-4 s, one of them runs it next.
- No setup: no account needed. Without one, the game signs in to Firebase anonymously (this computer only). The world code (6 letters) goes in the same box as a game code; after the first time it is in the world list.
- Nothing happens in an empty world (time stops), so fires and food wait for the players.
- Each runner keeps their own character: the save remembers whose character is the main one (hostId); others are guests by their Unity player id.
- Public always-open worlds are listed from the cloud, even when nobody runs them.
- (user) Offline, an always-open world cannot be played at all, and cannot be switched to "Only me" (the cloud changes first), so no copy splits from the shared one.
- (user) Cheats only for the world's creator (the cloud owner), whoever runs it; players the creator "op"s keep theirs (the creator's own choice).

## 2026-12-12 In-game guide for complete beginners (#223)
- (user) A guide that lets someone who knows nothing play, and that can be skipped. A box in the top-left corner asks for one thing at a time and moves on by itself when it is done (22 steps: look, walk, gather, bag, ideas, make, light and feed a fire, body gauges, drink, eat, sharp stone, more ways to get ideas, technology tree, skills, night).
- (user) It never asks for what cannot be done yet. While something is missing (the idea, the materials, a fire close by, being thirsty), the box says in orange what to do first, e.g. "Still missing: Stone ×3".
- (user) Teach every mechanic. After the steps, 21 one-time tips appear when they become relevant (danger, death, hurt, cold, thirst, hunger, tiredness, water, dead animal, raw food, unknown food, spear, throwing, torch, ember, fishing rod, bed, trap, building, new idea, skill up). Danger replaces any other tip. A tip closes with Space or after 40 s.
- (user) Animals leave the player alone during the guide's first 24 game hours, so a beginner is not killed mid-lesson. The start hour is saved, so restarting the guide is not a permanent shield.
- Skip and stop: F1 twice ends the guide and its tips. Esc menu: start the guide (from the beginning, tips back on), skip a step, end the guide. After 2 minutes on one step, Enter skips it. Debug: `tutorial start|next|end`.
- New worlds start the guide. Old saves load with the guide and tips off (those players already play); the menu starts it for them too.
- Guide numbers are the same for everyone (not tied to body type or skills): they teach, they are not gameplay.
- Saved: step index, start hour, tips on/off, tips already seen.


- 2026-12-13: Pause menu cut to Resume / Statistics / Settings / Save & leave (user approved docs/plans/pause-menu.html). Export and Quit live in the main menu; Change look on the K screen; guide: F1, or Settings on a gamepad. Statistics are per character (PlayerSave.stats); a co-op guest's kills are not counted.
- 2026-12-13: Co-op kick/ban/unban (#224): world owner and ops may use them; bans are saved per world by player id + name. A banned player is refused when the host would send the world (the ban list is only known once it is loaded), not at connection approval. Players without an account are named Stranger-xxxx.
- 2026-12-13: Co-op: others see the held item and blows/throws (arm posed in code, no new clips; a torch in another player's hand also lights, warms and scares animals near you). Any command that acts on a player takes their name right after it (give Dan torch); it runs on their computer, only for the owner/ops. Without an account a name (3-16 English letters, digits, _) is asked before going online; two in one world may not share it.
- 2026-12-13: Digging stick (#38): cattail roots can still be pulled by hand (old saves lose nothing); with the stick in hand it is 1.8x faster and gives 1 more root.
- 2026-12-13 (#120) Daytime birds: CC0 recording "Ambient Bird Sounds" (isaiah658), looped in AmbientAudio, fades out at night; winter x0.35, louder with Perception. No generated fallback.
- 2026-12-13 (#78) Wolf pup: killing a wolf may leave an orphan (35%, up to 65% with Perception), one at a time. Feed it raw or cooked meat by hand on 3 different days (2 with Perception 7+); it follows from the first meal and grows over 6 days. Tamed: E toggles stay/follow, it growls when a predator is near (wakes you), points at game, bites what you wounded and predators within 10 m. Predators do not attack it. Co-op: only the host feeds and orders it.
- 2026-12-13 (#78) The tamed wolf hunts hares by itself and brings 1 raw meat (2 with luck, by Gathering) to you, or to the place it guards; then rests 8 game hours. Only when a hare is within 40 m.
- 2026-12-13 (#78) Wolf orders: E cycles sit, guard here, follow; Ctrl+E picks it up (an 8 kg bag item; dropping it puts it down; after 2 game hours, +50% with Hands, it leaps out and refuses for 1 hour). G attacks the looked-at animal or player (players only with pvp), at nothing calls it off. Console (not a cheat): wolf follow|sit|guard|calm|defend|attack <player>|off. It swims after you.
- 2026-12-13 (#78) Tamed wolf needs: walks, runs or sprints by how far you are (breath 12 s, longer with Running); gets hungry over about two days (slower, weaker, eats its own catch; hold meat + E to feed); heals while fed, hunger alone never kills it; predators it fights bite back, and below 25% health it starts no fights. Skills Running, Hunting, Scent 0-10 grow with use. Console: wolf status; cheats: wolf health|hunger set|add <n>.
- 2026-12-13 (#113) Healing plants: a predator hit of 5+ leaves a wound (a wolf bites for 7), infected after a game day if untreated (fever: warmth swings), passing by itself after 3 days. Yarrow (+5 health) treats wound and infection; new plantain (+2) treats a fresh wound only, grows outside winter limits in open meadows. Toughness and body healing speed scale them.
- 2026-12-13 (#126) Snow weather is worked out from the world seed and the clock (not saved, not sent): all players see the same sky and old saves get snow at once. Ground snow = all that fell since the last summer minus what melted, hour by hour. It is drawn in each chunk's gravel layer slot (gravel goes under dirt), not a 5th terrain layer, which would draw the terrain twice on Low. No snow above 1 C (no rain yet).
- 2026-12-13 (#145) The long storm: 60% of winters, 3 game days at a random time in winter, 5-hour build-up and fade, a message 8 game hours before. In a blizzard: fog ~12 m (animals see less too), wind +0.6, -6 C in the open.
- 2026-12-13 (#126) Deep snow slows walking by up to 35% at 50 cm; strong builds (carry multiplier) lose less.
- 2026-12-13 (#61) Tracks: a print per stride for players and animals within 60 m of the camera, from a 6-cell atlas (wrapped human foot, reindeer hoof with dewclaws, wolf, hare, bear, mammoth). Each computer draws what it sees; not saved. They fade 3%/game hour, 80%/h in snowfall, faster in a blizzard; up to +75% longer with full Perception. At most 500 x particle quality.
- 2026-12-13 (#112) Melee blows land when the arm strikes (48% of a swing, 45% of a thrust), not when the swing starts; a tool put away mid-swing does not hit. Axe on wood: knock sound, chips thrown back, 0.07 s arm stop, 2.5 cm view jolt, scaled by chop power.
- 2026-12-13 (#125) Full-strength wind is -5 °C in all (the existing offset), not -5 on top. Movement (user): up to -35% into the wind, +15% with it, above 0.3 strength; push up to 0.8 m/s above 0.6; strong builds (carry multiplier) resist. Animals are not pushed.
- 2026-12-13 (#123 #193) Rain douses a campfire the same way for everyone online (no skill factor: the fire is shared); it does not douse a held torch or a lightning fire. Lightning does not hurt players; a burnt tree stays standing. Wetness from rain feeds the existing cold multiplier, which already varies by person.

- 2026-12-13 (#111) A soaked hide keeps half its insulation (scales with wetness). By day, outside shelter and rain, you dry at 45/h (night or sheltered 20/h, by a fire 120/h). Tree shade and clouds ignored. No body trait or skill moves these: drying is physics, and warmth loss already varies by person.
| 2026-12-13 | סד לרגל שבורה (#45) | מכינים משני מקלות וחבל, קושרים מהתיק. עם סד 3 ימים (ידיים מיומנות מקצרות), בלי סד פי 3. סוג האדם משנה את קצב ההחלמה. פקודה: leg break\|splint\|heal |
| 2026-12-13 | שומן (#109) | נופל מפשיטה: זאב 1, אייל 2, דוב 6, ממותה 12, ארנבת 0. דלק למדורה (15 דקות משחק). בלי אכילה, קלקול או לפיד משומן. הכמויות תלויות בגודל החיה; אף תכונה או מיומנות לא משנות אותן, כמו שאר הנפילות. |
