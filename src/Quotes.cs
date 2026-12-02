namespace Pauselune
{
    internal sealed class QuoteAuthor
    {
        private readonly string[] names;

        public QuoteAuthor(string en, string zh, string ja)
        {
            names = new[] { en, zh, ja };
        }

        // The original saved author name is shared across translations.
        public string Id { get { return names[(int)AppLanguage.SimplifiedChinese]; } }
        public string Name { get { return names[(int)L.Language]; } }
    }

    public sealed class Quote
    {
        private readonly QuoteAuthor author;
        private readonly string[] texts;
        public string Text { get { return texts[(int)L.Language]; } }
        public string Author { get { return author.Name; } }
        public string AuthorId { get { return author.Id; } }
        public string Source { get; private set; }
        public string SourceUrl { get; private set; }

        internal Quote(QuoteAuthor author, string source, string sourceUrl, string en, string zh, string ja)
        {
            this.author = author;
            texts = new[] { en, zh, ja };
            Source = source;
            SourceUrl = sourceUrl;
        }
    }

    public static class Quotes
    {
        private static readonly QuoteAuthor Author1 = new QuoteAuthor("Ralph Waldo Emerson", "拉尔夫·沃尔多·爱默生", "ラルフ・ウォルドー・エマソン");
        private static readonly QuoteAuthor Author2 = new QuoteAuthor("Henry David Thoreau", "亨利·戴维·梭罗", "ヘンリー・デイヴィッド・ソロー");
        private static readonly QuoteAuthor Author3 = new QuoteAuthor("Marcus Aurelius", "马可·奥勒留", "マルクス・アウレリウス");
        private static readonly QuoteAuthor Author4 = new QuoteAuthor("Epictetus", "爱比克泰德", "エピクテトス");
        private static readonly QuoteAuthor Author5 = new QuoteAuthor("Helen Keller", "海伦·凯勒", "ヘレン・ケラー");
        private static readonly QuoteAuthor Author6 = new QuoteAuthor("Booker T. Washington", "布克·T·华盛顿", "ブッカー・T・ワシントン");
        private static readonly QuoteAuthor Author7 = new QuoteAuthor("Benjamin Franklin", "本杰明·富兰克林", "ベンジャミン・フランクリン");
        private static readonly QuoteAuthor Author8 = new QuoteAuthor("Confucius", "孔子", "孔子");
        private static readonly QuoteAuthor Author9 = new QuoteAuthor("Laozi", "老子", "老子");
        private static readonly QuoteAuthor Author10 = new QuoteAuthor("Xunzi", "荀子", "荀子");
        private static readonly QuoteAuthor Author11 = new QuoteAuthor("Alfred, Lord Tennyson", "阿尔弗雷德·丁尼生", "アルフレッド・テニスン");
        private static readonly QuoteAuthor Author12 = new QuoteAuthor("Henry Wadsworth Longfellow", "亨利·沃兹沃思·朗费罗", "ヘンリー・ワズワース・ロングフェロー");
        private static readonly QuoteAuthor Author13 = new QuoteAuthor("Qu Yuan", "屈原", "屈原");
        private static readonly QuoteAuthor Author14 = new QuoteAuthor("Mencius", "孟子", "孟子");
        private static readonly QuoteAuthor Author15 = new QuoteAuthor("Zhuangzi", "庄子", "荘子");
        private static readonly QuoteAuthor Author16 = new QuoteAuthor("Sima Qian", "司马迁", "司馬遷");
        private static readonly QuoteAuthor Author17 = new QuoteAuthor("Tao Yuanming", "陶渊明", "陶淵明");
        private static readonly QuoteAuthor Author18 = new QuoteAuthor("Li Bai", "李白", "李白");
        private static readonly QuoteAuthor Author19 = new QuoteAuthor("Du Fu", "杜甫", "杜甫");
        private static readonly QuoteAuthor Author20 = new QuoteAuthor("Lu You", "陆游", "陸游");
        private static readonly QuoteAuthor Author21 = new QuoteAuthor("Wang Anshi", "王安石", "王安石");
        private static readonly QuoteAuthor Author22 = new QuoteAuthor("Su Shi", "苏轼", "蘇軾");
        private static readonly QuoteAuthor Author23 = new QuoteAuthor("Liu Yuxi", "刘禹锡", "劉禹錫");
        private static readonly QuoteAuthor Author24 = new QuoteAuthor("Wang Bo", "王勃", "王勃");
        private static readonly QuoteAuthor Author25 = new QuoteAuthor("Zhu Xi", "朱熹", "朱熹");

        public static readonly Quote[] All =
        {
            new Quote(Author1, "《自立》", "https://www.gutenberg.org/cache/epub/2944/pg2944-images.html", "Nothing can bring you peace but yourself.", "唯有你自己，才能带给自己平静。", "あなたに平安をもたらせるのは、あなた自身だけだ。"),
            new Quote(Author1, "《自立》", "https://www.gutenberg.org/cache/epub/2944/pg2944-images.html", "Trust thyself: every heart vibrates to that iron string.", "相信自己：每一颗心都会为那根铁弦而震动。", "自分を信じなさい。誰の心も、その鉄の弦に共鳴する。"),
            new Quote(Author1, "《自立》", "https://www.gutenberg.org/cache/epub/2944/pg2944-images.html", "Nothing is at last sacred but the integrity of your own mind.", "到最后，唯有你内心的完整不可侵犯。", "つまるところ、何よりも大切なのは、自分の心に誠実であることだ。"),
            new Quote(Author1, "《自立》", "https://www.gutenberg.org/cache/epub/2944/pg2944-images.html", "Insist on yourself; never imitate.", "坚持做自己，永不模仿别人。", "自分を貫きなさい。決して人まねをしてはいけない。"),
            new Quote(Author1, "《自立》", "https://www.gutenberg.org/cache/epub/2944/pg2944-images.html", "A foolish consistency is the hobgoblin of little minds.", "愚蠢地追求一成不变，是狭隘心灵的心魔。", "愚かなまでに一貫性にこだわるのは、狭い心を悩ませる悪鬼だ。"),
            new Quote(Author2, "《瓦尔登湖·经济篇》", "https://www.gutenberg.org/cache/epub/205/pg205-images.html", "It is never too late to give up our prejudices.", "摒弃偏见，永远不会太迟。", "偏見を捨てるのに遅すぎることはない。"),
            new Quote(Author2, "《瓦尔登湖·结束语》", "https://www.gutenberg.org/cache/epub/205/pg205-images.html", "Rather than love, than money, than fame, give me truth.", "比起爱情、金钱与名声，请给我真理。", "愛よりも、金よりも、名声よりも、私に真実を与えてほしい。"),
            new Quote(Author2, "《瓦尔登湖·结束语》", "https://www.gutenberg.org/cache/epub/205/pg205-images.html", "Things do not change; we change.", "事物并未改变，改变的是我们。", "物事は変わらない。変わるのは私たちだ。"),
            new Quote(Author2, "《瓦尔登湖·结束语》", "https://www.gutenberg.org/cache/epub/205/pg205-images.html", "The day dawns only to which we are awake.", "只有我们醒来的那一天，黎明才真正到来。", "私たちが目を覚ました日だけが、本当に明けるのだ。"),
            new Quote(Author2, "《瓦尔登湖·结束语》", "https://www.gutenberg.org/cache/epub/205/pg205-images.html", "If you have built castles in the air, your work need not be lost; that is where they should be. Now put the foundations under them.", "如果你已筑起空中楼阁，你的努力未必白费；它们就该在那里。现在，为它们打下地基。", "空中に城を築いても、その努力は無駄ではない。城はそこにあるべきなのだ。今度はその下に土台を築こう。"),
            new Quote(Author3, "《沉思录》10.16", "https://classics.mit.edu/Antoninus/meditations.10.ten.html", "Stop talking about what a good person should be. Be one.", "别再谈论好人应该是什么样，去成为那样的人。", "善い人とはどんな人か、もう論じるのはやめよう。自分がそうなればいい。"),
            new Quote(Author3, "《沉思录》6.6", "https://classics.mit.edu/Antoninus/meditations.6.six.html", "The best revenge is to be unlike the person who did the wrong.", "最好的报复，就是不变得和作恶者一样。", "最善の復讐は、悪事を働いた相手と同じ人間にならないことだ。"),
            new Quote(Author3, "《沉思录》12.17", "https://classics.mit.edu/Antoninus/meditations.12.twelve.html", "If it is not right, do not do it. If it is not true, do not say it.", "不正当的事，不做；不真实的话，不说。", "正しくないことはするな。真実でないことは言うな。"),
            new Quote(Author3, "《沉思录》7.59", "https://classics.mit.edu/Antoninus/meditations.7.seven.html", "Look within. Within is the spring of goodness, ready to flow as long as you keep digging.", "向内看。善的源泉就在心中，只要不断挖掘，它就会不断涌流。", "内に目を向けなさい。善の泉は自分の中にあり、掘り続ける限り湧き出る。"),
            new Quote(Author3, "《沉思录》5.16", "https://classics.mit.edu/Antoninus/meditations.5.five.html", "Your mind takes the shape of the thoughts you dwell on. The soul is dyed by its thoughts.", "你经常怀有什么思想，你的心灵就会呈现什么样貌；灵魂会被思想染色。", "心は繰り返し抱く考えに形づくられ、魂はその考えに染まる。"),
            new Quote(Author3, "《沉思录》8.33", "https://classics.mit.edu/Antoninus/meditations.8.eight.html", "Accept good fortune without arrogance; be ready to let it go.", "接受财富或顺境时不傲慢，也随时准备放手。", "幸運をおごらずに受け取り、いつでも手放せるようにしておこう。"),
            new Quote(Author3, "《沉思录》5.20", "https://classics.mit.edu/Antoninus/meditations.5.five.html", "What impedes action can advance it. What stands in the way can become the way.", "阻碍行动的事物，也能成为行动的助力；挡住道路的障碍，也能帮助我们前行。", "行動を妨げるものが、行動を前に進める。道をふさぐものが、進む道になる。"),
            new Quote(Author3, "《沉思录》5.1", "https://classics.mit.edu/Antoninus/meditations.5.five.html", "When you are reluctant to get up in the morning, remind yourself: I am getting up to do the work of a human being.", "清晨不愿起床时，提醒自己：我要起来，去做一个人应做的事。", "朝、起きるのがつらいときは思い出そう。人としてなすべきことをするために起きるのだ。"),
            new Quote(Author4, "《手册》第5节", "https://classics.mit.edu/Epictetus/epicench.html", "People are disturbed not by things, but by their judgments about things.", "困扰人的并不是事情本身，而是人对事情的看法。", "人を悩ませるのは物事そのものではなく、それをどう受け止めるかだ。"),
            new Quote(Author4, "《手册》第46节", "https://classics.mit.edu/Epictetus/epicench.html", "Do not call yourself a philosopher or talk at length about your principles. Put them into practice.", "不要到处自称哲学家，也不要大谈道理；要照着道理去行动。", "哲学者を名乗ったり、教えを長々と語ったりするより、実践しなさい。"),
            new Quote(Author5, "《乐观》", "https://www.gutenberg.org/files/31622/31622-h/31622-h.htm", "Although the world is full of suffering, it is full also of the overcoming of it.", "虽然世界充满苦难，但也充满战胜苦难的力量。", "世界は苦しみに満ちているが、それを乗り越える力にも満ちている。"),
            new Quote(Author5, "《乐观》", "https://www.gutenberg.org/files/31622/31622-h/31622-h.htm", "Optimism is the faith that leads to achievement. Nothing can be done without hope.", "乐观是通向成就的信念；没有希望，就无法有所作为。", "楽観は達成へと導く信念だ。希望がなければ何も成し遂げられない。"),
            new Quote(Author6, "《超越奴役》第2章", "https://www.gutenberg.org/files/2376/2376-h/2376-h.htm", "Success is measured less by the position one has reached than by the obstacles one has overcome along the way.", "衡量成功的，不只是一个人在生活中到达的位置，更是他在追求成功时克服的障碍。", "成功は、たどり着いた地位よりも、そこまでに乗り越えた障害で測られる。"),
            new Quote(Author6, "《超越奴役》", "https://www.gutenberg.org/files/2376/2376-h/2376-h.htm", "I would not permit any man, no matter what his colour might be, to narrow and degrade my soul by making me hate him.", "无论一个人是什么肤色，我都不会允许他通过让我憎恨他，来使我的灵魂狭隘而堕落。", "相手がどんな肌の色であっても、憎しみによって私の心を狭め、おとしめることは許さない。"),
            new Quote(Author7, "《致富之道》，收录于《自传》附录", "https://www.gutenberg.org/cache/epub/36151/pg36151-images.html", "Dost thou love life? Then do not squander time, for that is the stuff life is made of.", "你热爱生命吗？那么就不要浪费时间，因为生命正是由时间构成的。", "人生を愛するなら、時間を浪費してはいけない。人生は時間でできているのだから。"),
            new Quote(Author7, "《致富之道》，收录于《自传》附录", "https://www.gutenberg.org/cache/epub/36151/pg36151-images.html", "Lost time is never found again.", "失去的时间，再也找不回来。", "失った時間は二度と戻らない。"),
            new Quote(Author7, "《致富之道》，收录于《自传》附录", "https://www.gutenberg.org/cache/epub/36151/pg36151-images.html", "Diligence is the mother of good luck.", "勤勉是好运之母。", "勤勉は幸運の母である。"),
            new Quote(Author8, "《论语·子罕》9.26", "https://www.gutenberg.org/cache/epub/23839/pg23839-images.html", "You may take away the commander of an army, but you cannot take away the resolve of an ordinary person.", "三军可夺帅也，匹夫不可夺志也。", "大軍から将を奪うことはできても、一人の人から志を奪うことはできない。"),
            new Quote(Author8, "《论语·子罕》9.28", "https://www.gutenberg.org/cache/epub/23839/pg23839-images.html", "Only when the year turns cold do we see that pines and cypresses are the last to wither.", "岁寒，然后知松柏之后凋也。", "寒さが訪れて初めて、松や柏が最後までしおれないことを知る。"),
            new Quote(Author8, "《论语·卫灵公》15.10", "https://www.gutenberg.org/cache/epub/23839/pg23839-images.html", "A craftsperson who wishes to do good work must first sharpen their tools.", "工欲善其事，必先利其器。", "職人がよい仕事をしようと思うなら、まず道具を研がなければならない。"),
            new Quote(Author8, "《论语·卫灵公》15.21", "https://www.gutenberg.org/cache/epub/23839/pg23839-images.html", "A person of character looks to themselves; a petty person looks to others.", "君子求诸己，小人求诸人。", "立派な人は自分に求め、器の小さな人は他人に求める。"),
            new Quote(Author9, "《道德经》第64章", "https://ctext.org/dao-de-jing/zh", "A journey of a thousand miles begins beneath your feet.", "千里之行，始于足下。", "千里の道も足もとから始まる。"),
            new Quote(Author9, "《道德经》第33章", "https://ctext.org/dao-de-jing/zh", "Those who overcome others have strength; those who overcome themselves are mighty.", "胜人者有力，自胜者强。", "人に勝つ者には力があり、自分に勝つ者は強い。"),
            new Quote(Author9, "《道德经》第64章", "https://ctext.org/dao-de-jing/zh", "A tree you can barely embrace grows from a tiny shoot; a nine-story tower begins with a heap of earth.", "合抱之木，生于毫末；九层之台，起于累土。", "両腕で抱えるほどの木も小さな芽から育ち、九重の塔もひと盛りの土から始まる。"),
            new Quote(Author10, "《荀子·劝学》", "https://www.chinakongzi.org/kzsf/lsjd/xunzi/200711/t20071123_29689.htm", "Keep carving, and even metal and stone can be engraved.", "锲而不舍，金石可镂。", "彫り続ければ、金属や石にも刻むことができる。"),
            new Quote(Author10, "《荀子·劝学》", "https://www.chinakongzi.org/kzsf/lsjd/xunzi/200711/t20071123_29689.htm", "Without accumulating small steps, you cannot travel a thousand miles. Without gathering little streams, there can be no rivers or seas.", "不积跬步，无以致千里；不积小流，无以成江海。", "小さな歩みを重ねなければ千里に届かず、小さな流れが集まらなければ大河や海にはならない。"),
            new Quote(Author11, "《尤利西斯》第70行", "https://rpo.library.utoronto.ca/content/ulysses", "To strive, to seek, to find, and not to yield.", "奋斗、探索、发现，永不屈服。", "努め、探し、見いだし、屈しない。"),
            new Quote(Author12, "《人生礼赞》", "https://poets.org/poem/psalm-life/print", "Act,—act in the living Present!", "行动吧——就在活生生的当下行动！", "行動せよ。生きているこの今に、行動せよ。"),
            new Quote(Author12, "《人生礼赞》", "https://poets.org/poem/psalm-life/print", "Still achieving, still pursuing, / Learn to labor and to wait.", "不断成就，不断追求；学会劳动，也学会等待。", "成し遂げ、求め続けながら、励むことと待つことを学ぼう。"),
            new Quote(Author12, "《人生礼赞》", "https://poets.org/poem/psalm-life/print", "But to act, that each to-morrow / Find us farther than to-day.", "行动起来，让每一个明天都比今天更进一步。", "行動しよう。明日が来るたび、今日より少し先へ進んでいられるように。"),
            new Quote(Author13, "《离骚》", "https://zh.wikisource.org/wiki/%E9%9B%A2%E9%A8%B7", "The road stretches far into the distance. I will search above and below.", "路漫漫其修远兮，吾将上下而求索。", "道は果てしなく遠い。それでも私は、天にも地にも答えを求めてゆく。"),
            new Quote(Author13, "《离骚》", "https://zh.wikisource.org/wiki/%E9%9B%A2%E9%A8%B7", "This is what my heart holds dear. Though I die nine times, I will have no regrets.", "亦余心之所善兮，虽九死其犹未悔。", "これこそ心から望むこと。たとえ九度死んでも悔いはない。"),
            new Quote(Author14, "《孟子·尽心下》", "https://zh.wikisource.org/wiki/%E5%AD%9F%E5%AD%90/%E7%9B%A1%E5%BF%83%E4%B8%8B", "Better to have no books than to believe everything they say.", "尽信书，则不如无书。", "書物のすべてを信じるくらいなら、書物がないほうがよい。"),
            new Quote(Author14, "《孟子·离娄下》", "https://zh.wikisource.org/wiki/%E5%AD%9F%E5%AD%90/%E9%9B%A2%E5%A9%81%E4%B8%8B", "Those who care for others are cared for in return; those who respect others are respected in return.", "爱人者，人恒爱之；敬人者，人恒敬之。", "人を愛する者は人に愛され、人を敬う者は人に敬われる。"),
            new Quote(Author15, "《庄子·养生主》", "https://zh.wikisource.org/wiki/%E8%8E%8A%E5%AD%90/%E9%A4%8A%E7%94%9F%E4%B8%BB", "Our lives have limits, but knowledge has none.", "吾生也有涯，而知也无涯。", "私たちの命には限りがあるが、知には限りがない。"),
            new Quote(Author16, "《史记·李将军列传（引谚语）》", "https://zh.wikisource.org/wiki/%E5%8F%B2%E8%A8%98/%E5%8D%B7109", "Peach and plum trees say nothing, yet a path forms beneath them.", "桃李不言，下自成蹊。", "桃やすももは何も語らない。それでも、その下にはおのずと小道ができる。"),
            new Quote(Author16, "《史记·太史公自序（引《易》）》", "https://zh.wikisource.org/wiki/%E5%8F%B2%E8%A8%98/%E5%8D%B7130", "Miss by a hair at the start, and the error grows to a thousand miles.", "失之毫厘，差以千里。", "初めはわずかなずれでも、やがて千里の隔たりになる。"),
            new Quote(Author17, "《饮酒·其五》", "https://zh.wikisource.org/wiki/%E9%99%B6%E6%B7%B5%E6%98%8E%E9%9B%86/%E5%8D%B7%E4%B8%89", "I pick chrysanthemums under the eastern fence and quietly behold the southern hills.", "采菊东篱下，悠然见南山。", "東の垣根の下で菊を摘み、のどかに南の山を眺める。"),
            new Quote(Author17, "《杂诗·其一》", "https://zh.wikisource.org/wiki/%E9%99%B6%E6%B7%B5%E6%98%8E%E9%9B%86/%E5%8D%B7%E5%9B%9B", "The prime of life does not return, and a day does not dawn twice.", "盛年不重来，一日难再晨。", "若い盛りは二度と戻らず、一日に朝は二度来ない。"),
            new Quote(Author17, "《杂诗·其一》", "https://zh.wikisource.org/wiki/%E9%99%B6%E6%B7%B5%E6%98%8E%E9%9B%86/%E5%8D%B7%E5%9B%9B", "Do your best while there is time. The years wait for no one.", "及时当勉励，岁月不待人。", "今のうちに励みなさい。歳月は誰も待ってはくれない。"),
            new Quote(Author18, "《行路难·其一》", "https://zh.wikisource.org/wiki/%E8%A1%8C%E8%B7%AF%E9%9B%A3_(%E6%9D%8E%E7%99%BD)", "The time will come to ride the wind and break the waves. I will hoist my sail and cross the sea.", "长风破浪会有时，直挂云帆济沧海。", "風に乗り波を越える時はきっと来る。帆を高く掲げて、大海を渡ろう。"),
            new Quote(Author18, "《将进酒》", "https://zh.wikisource.org/wiki/%E5%B0%87%E9%80%B2%E9%85%92_(%E6%9D%8E%E7%99%BD)", "The gifts I was born with have their use. A thousand pieces of gold, once spent, can come again.", "天生我材必有用，千金散尽还复来。", "天から授かった才には、きっと使い道がある。千金を使い果たしても、また手に入る。"),
            new Quote(Author19, "《望岳》", "https://zh.wikisource.org/wiki/%E6%9C%9B%E5%B6%BD_(%E5%B2%B1%E5%AE%97%E5%A4%AB%E5%A6%82%E4%BD%95)", "One day I will reach the highest summit and see how small the other mountains look below.", "会当凌绝顶，一览众山小。", "いつか一番高い頂に立ち、眼下の山々を小さく見渡そう。"),
            new Quote(Author19, "《奉赠韦左丞丈二十二韵》", "https://zh.wikisource.org/wiki/%E5%A5%89%E8%B4%88%E9%9F%8B%E5%B7%A6%E4%B8%9E%E4%B8%88%E4%BA%8C%E5%8D%81%E4%BA%8C%E9%9F%BB", "Read ten thousand volumes, and your pen will move as if inspired.", "读书破万卷，下笔如有神。", "万巻の書を読み抜けば、筆を執るとき神が宿るかのようだ。"),
            new Quote(Author20, "《游山西村》", "https://zh.wikisource.org/wiki/%E9%81%8A%E5%B1%B1%E8%A5%BF%E6%9D%91", "Beyond mountain upon mountain and stream upon stream, the road seems lost. Then, among dark willows and bright flowers, another village appears.", "山重水复疑无路，柳暗花明又一村。", "山が重なり川が曲がって、道が尽きたかと思う。すると濃い柳と明るい花の向こうに、また村が現れる。"),
            new Quote(Author20, "《冬夜读书示子聿》", "https://zh.wikisource.org/wiki/%E5%86%AC%E5%A4%9C%E8%AE%80%E6%9B%B8%E7%A4%BA%E5%AD%90%E8%81%BF", "What you learn from books can only take you so far. To understand it deeply, do it yourself.", "纸上得来终觉浅，绝知此事要躬行。", "本で得た知識だけでは理解は浅い。本当に知るには、自分でやってみることだ。"),
            new Quote(Author21, "《登飞来峰》", "https://zh.wikisource.org/wiki/%E7%99%BB%E9%A3%9B%E4%BE%86%E5%B3%B0", "I do not fear drifting clouds blocking my view. I stand on the highest level.", "不畏浮云遮望眼，自缘身在最高层。", "流れる雲が視界を遮ることを恐れない。私はいちばん高いところに立っているからだ。"),
            new Quote(Author22, "《定风波》", "https://zh.wikisource.org/wiki/%E5%AE%9A%E9%A2%A8%E6%B3%A2_(%E8%8E%AB%E8%81%BD%E7%A9%BF%E6%9E%97%E6%89%93%E8%91%89%E8%81%B2)", "A bamboo staff and straw sandals are lighter than a horse. What is there to fear? Let the mist and rain fall on my straw cloak all my days.", "竹杖芒鞋轻胜马，谁怕？一蓑烟雨任平生。", "竹の杖とわらじは馬より身軽だ。何を恐れよう。蓑ひとつで、一生の雨もそのまま受けとめよう。"),
            new Quote(Author22, "《临江仙·送钱穆父》", "https://zh.wikisource.org/wiki/%E8%87%A8%E6%B1%9F%E4%BB%99_(%E8%98%87%E8%BB%BE)/%E9%80%81%E9%8C%A2%E7%A9%86%E7%88%B6", "Life is like an inn, and I too am a traveler.", "人生如逆旅，我亦是行人。", "人生は旅の宿のようなもの。私もまた一人の旅人だ。"),
            new Quote(Author23, "《酬乐天扬州初逢席上见赠》", "https://zh.wikisource.org/wiki/%E9%85%AC%E6%A8%82%E5%A4%A9%E6%8F%9A%E5%B7%9E%E5%88%9D%E9%80%A2%E5%B8%AD%E4%B8%8A%E8%A6%8B%E8%B4%88", "A thousand sails pass the sunken boat. Before the ailing tree, ten thousand others greet the spring.", "沉舟侧畔千帆过，病树前头万木春。", "沈んだ舟のそばを千の帆が過ぎ、弱った木の前では万の木が春を迎える。"),
            new Quote(Author23, "《浪淘沙九首·其八》", "https://zh.wikisource.org/wiki/%E6%B5%AA%E6%B7%98%E6%B2%99_(%E5%8A%89%E7%A6%B9%E9%8C%AB)", "Sift and wash a thousand times. Only after the sand is gone does the gold appear.", "千淘万漉虽辛苦，吹尽狂沙始到金。", "何度も砂を洗い分けるのは骨が折れる。砂を洗い尽くして、ようやく金が姿を見せる。"),
            new Quote(Author24, "《滕王阁序》", "https://zh.wikisource.org/wiki/%E6%BB%95%E7%8E%8B%E9%96%A3%E5%BA%8F", "The morning may be gone, but there is still time before sunset.", "东隅已逝，桑榆非晚。", "朝を逃しても、日暮れまではまだ間に合う。"),
            new Quote(Author24, "《滕王阁序》", "https://zh.wikisource.org/wiki/%E6%BB%95%E7%8E%8B%E9%96%A3%E5%BA%8F", "Grow more determined with age. Even in hardship, hold fast to your highest hopes.", "老当益壮，宁移白首之心？穷且益坚，不坠青云之志。", "年を重ねるほど志を強く持とう。苦境にあっても、高い志を手放すまい。"),
            new Quote(Author25, "《观书有感·其一》", "https://zh.wikisource.org/wiki/%E8%A7%80%E6%9B%B8%E6%9C%89%E6%84%9F", "How can the pond be so clear? Fresh water keeps flowing from its source.", "问渠那得清如许？为有源头活水来。", "なぜ池の水はこれほど澄んでいるのか。源から絶えず新しい水が流れ込むからだ。"),
        };
    }
}
