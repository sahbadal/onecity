using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Ready-made questions and lines in Hinglish. Change them, or write your own in any language.</summary>
    internal static class StarterSpeech
    {
        private static readonly (string Topic, string Text, string Words)[] s_questions =
        {
            ("HowAreYou", "Kaise ho?", "kaise ho, kaisi ho, kaise hain, kya haal, how are you, kaisa chal raha"),
            ("WhatAreYouDoing", "Kya kar rahe ho?", "kya kar rahe, kya kar rahi, kya karte, what are you doing"),
            ("WhereAreYouGoing", "Kahan ja rahe ho?", "kahan, kaha, kidhar, where, where are you going"),
            ("WhatIsHappening", "Yahan kya ho raha hai?", "kya ho raha, kya hua, what is happening, what happened, kya chal raha"),
            ("AboutYou", "Apne baare mein batao", "naam, name, kaun ho, who are you, apne baare")
        };

        private static readonly (string Topic, string When, string Text)[] s_lines =
        {
            ("Greeting", "", "Namaste ji!"),
            ("Greeting", "", "Hello! Kaise ho?"),
            ("Greeting", "", "Haan ji, boliye."),
            ("Greeting", "Morning", "Good morning!"),
            ("Greeting", "Morning", "Good morning! Aaj jaldi nikal gaye?"),
            ("Greeting", "Evening", "Good evening ji!"),
            ("Greeting", "Night", "Hello! Itni raat ko bahar?"),
            ("Greeting", "Student", "Hey! Kya scene hai?"),
            ("Greeting", "Student", "Hi bro, bolo!"),
            ("Greeting", "Tourist", "Hello! Aap yahin ke ho kya?"),
            ("Greeting", "Senior", "Haan beta, bolo."),
            ("Greeting", "Senior", "Jeete raho beta! Kya baat hai?"),
            ("Greeting", "Going To Work", "Hello! Jaldi bolo, office ka time ho raha hai."),
            ("Greeting", "With Friend", "Hello! Ye {friend} hai, mere saath."),
            ("Greeting", "Working", "Ji, welcome! Kya help karun?"),
            ("Greeting", "Rain", "Arre, baarish mein bhi ghoom rahe ho?"),
            ("Greeting", "Festival", "Hello! Mela dekha kya?"),
            ("Greeting", "Crossing, Walking", "Ek second, pehle road cross kar {leta|leti} hoon!"),

            ("Goodbye", "", "Chalo, phir milte hain!"),
            ("Goodbye", "", "Accha, main {chalta|chalti} hoon. Bye!"),
            ("Goodbye", "", "Theek hai ji, take care."),
            ("Goodbye", "Student", "Okay bye, milte hain!"),
            ("Goodbye", "Senior", "Khush raho beta, phir milenge."),
            ("Goodbye", "Tourist", "Nice meeting you! Bye."),
            ("Goodbye", "Going To Work", "Chalo, late ho {raha|rahi} hoon. Bye!"),
            ("Goodbye", "Rain", "Chalo, bheegne se pehle nikalte hain. Bye!"),
            ("Goodbye", "Working", "Thank you, phir aana!"),
            ("Goodbye", "Night", "Good night! Sambhal ke jaana."),

            ("HowAreYou", "", "Main theek hoon, aap batao?"),
            ("HowAreYou", "Fine", "Ekdum badhiya! Aaj mood accha hai."),
            ("HowAreYou", "Fine", "Sab first class! Aap sunao."),
            ("HowAreYou", "Fine, Student", "Full mast! Bas assignment baaki hai."),
            ("HowAreYou", "Fine, Senior", "Bhagwan ki daya hai beta, sab theek."),
            ("HowAreYou", "Fine, Tourist", "Bahut accha! Ye city toh mast hai."),
            ("HowAreYou", "Hunger", "Theek hoon, par bhookh bahut lagi hai yaar."),
            ("HowAreYou", "Hunger", "Pet mein chuhe daud rahe hain, baaki sab theek!"),
            ("HowAreYou", "Tiredness, !Sitting", "Thoda thak {gaya|gayi} hoon, bas baithne ki jagah mil jaye."),
            ("HowAreYou", "Tiredness, Senior", "Ghutne dard kar rahe hain beta. Umar ho gayi."),
            ("HowAreYou", "Tiredness, Sitting", "Pair dukh rahe the, ab baith ke thoda aaram hai."),
            ("HowAreYou", "Doing, Eat On Bench", "Bhookh lagi thi, ab kha ke mast lag raha hai!"),
            ("HowAreYou", "Doing, Eat Standing", "Bhookh lagi thi, ab kha ke mast lag raha hai!"),
            ("HowAreYou", "Doing, Drink", "Pyaas lagi thi, ab jaan mein jaan aayi."),
            ("HowAreYou", "Boredom", "Bore ho {raha|rahi} hoon yaar, kuch karne ko nahi hai."),
            ("HowAreYou", "Thirst", "Pyaas lagi hai, kuch thanda mil jaye toh maza aa jaye."),
            ("HowAreYou", "News", "Theek hoon. Bas subah se phone check nahi kiya."),
            ("HowAreYou", "Rain, !Working", "Bheeg {gaya|gayi} yaar, baaki sab theek!"),
            ("HowAreYou", "Festival", "Aaj toh full enjoy! Mela laga hai na."),
            ("HowAreYou", "Going To Work", "Thoda stress hai, office pahunchna hai."),
            ("HowAreYou", "Working", "Badhiya! Bas kaam chal raha hai."),
            ("HowAreYou", "Explosion", "Abhi tak haath kaanp rahe hain mere!"),

            ("WhatAreYouDoing", "", "Bas, thoda ghoom {raha|rahi} hoon."),
            ("WhatAreYouDoing", "", "Kuch khaas nahi, walk pe {nikla|nikli} hoon."),
            ("WhatAreYouDoing", "Tourist", "City ghoom {raha|rahi} hoon, photos le {raha|rahi} hoon."),
            ("WhatAreYouDoing", "Senior", "Doctor ne bola hai roz walk karo, toh kar {raha|rahi} hoon."),
            ("WhatAreYouDoing", "With Friend", "{friend} ke saath ghoom {raha|rahi} hoon."),
            ("WhatAreYouDoing", "Going To Work", "Kaam pe ja {raha|rahi} hoon."),
            ("WhatAreYouDoing", "Talking", "Gappe maar {raha|rahi} hoon, aap bhi aa jao."),
            ("WhatAreYouDoing", "Working", "Duty pe hoon ji, {job} mein."),
            ("WhatAreYouDoing", "Waiting, On The Way, !Sitting", "Line mein {khada|khadi} hoon, dekho kab number aata hai."),
            ("WhatAreYouDoing", "Going Home", "Bas ghar ja {raha|rahi} hoon, aaj ke liye itna hi."),
            ("WhatAreYouDoing", "Doing, Eat On Bench", "Aaram se baith ke kha {raha|rahi} hoon. Aap khaoge?"),
            ("WhatAreYouDoing", "Doing, Eat Standing", "Snack kha {raha|rahi} hoon, bahut tasty hai!"),
            ("WhatAreYouDoing", "Doing, Drink", "Kuch pee {raha|rahi} hoon, gala sookh gaya tha."),
            ("WhatAreYouDoing", "Doing, Rest On Bench", "Thoda rest kar {raha|rahi} hoon, pair dukh rahe the."),
            ("WhatAreYouDoing", "Doing, Lean And Rest", "Do minute saans le {raha|rahi} hoon."),
            ("WhatAreYouDoing", "Doing, Check Phone", "Messages dekh {raha|rahi} hoon."),
            ("WhatAreYouDoing", "Doing, Text While Walking", "Bas, ek message ka reply kar {raha|rahi} hoon."),
            ("WhatAreYouDoing", "Doing, Make A Call", "Ghar se call aaya hai, baat kar {raha|rahi} hoon."),
            ("WhatAreYouDoing", "Doing, Take Photo", "Photo le {raha|rahi} hoon. Accha view hai na?"),
            ("WhatAreYouDoing", "Doing, Look At Shop", "Window shopping! Dekhne ke paise nahi lagte."),
            ("WhatAreYouDoing", "Doing, Go Shopping", "Shopping kar {raha|rahi} hoon."),
            ("WhatAreYouDoing", "Doing, Wait For Bus", "Bus ka wait kar {raha|rahi} hoon, hamesha late aati hai."),
            ("WhatAreYouDoing", "Doing, Get Cash", "ATM se cash nikal {raha|rahi} hoon."),
            ("WhatAreYouDoing", "Doing, Search Pockets", "Arre yaar, paise yahin toh rakhe the..."),
            ("WhatAreYouDoing", "On The Way, Get Cash", "ATM dhoondh {raha|rahi} hoon, cash khatam ho gaya."),
            ("WhatAreYouDoing", "On The Way, Rest On Bench", "Baithne ki jagah dhoondh {raha|rahi} hoon, thak {gaya|gayi}."),
            ("WhatAreYouDoing", "On The Way, Look At Shop", "Shops dekhne {nikla|nikli} hoon."),
            ("WhatAreYouDoing", "On The Way, Go Shopping", "Shopping ke liye {nikla|nikli} hoon."),
            ("WhatAreYouDoing", "On The Way, Wait For Bus", "Bus pakadni hai, bus stop ja {raha|rahi} hoon."),
            ("WhatAreYouDoing", "On The Way, Buy Food", "Khaane ka stall dhoondh {raha|rahi} hoon."),
            ("WhatAreYouDoing", "On The Way, Buy Drink", "Kuch thanda lene ja {raha|rahi} hoon."),
            ("WhatAreYouDoing", "On The Way, Eat On Bench", "Khaana le liya, ab baithne ki jagah chahiye."),
            ("WhatAreYouDoing", "Festival, Gather", "Mela enjoy kar {raha|rahi} hoon!"),
            ("WhatAreYouDoing", "Rain, Take Shelter", "Baarish rukne ka wait kar {raha|rahi} hoon."),
            ("WhatAreYouDoing", "Rain, !Take Shelter, !Sitting, !Working", "Baarish se bachne ki koshish kar {raha|rahi} hoon!"),

            ("WhereAreYouGoing", "", "Kahin khaas nahi, bas aise hi."),
            ("WhereAreYouGoing", "", "Aage tak ja ke wapas aa {jaunga|jaungi}, bas."),
            ("WhereAreYouGoing", "Tourist", "Pata nahi! Jahan accha lage, wahan."),
            ("WhereAreYouGoing", "With Friend", "{friend} se poochho, mujhe bhi nahi pata!"),
            ("WhereAreYouGoing", "Going To Work", "{job} ja {raha|rahi} hoon, wahin kaam {karta|karti} hoon."),
            ("WhereAreYouGoing", "Going Home", "Ghar! Bahut ho gaya aaj."),
            ("WhereAreYouGoing", "Going Home, Night", "Ghar ja {raha|rahi} hoon, raat ho gayi."),
            ("WhereAreYouGoing", "Working", "Kahin nahi, meri duty yahin hai."),
            ("WhereAreYouGoing", "Sitting", "Abhi toh kahin nahi, aaram se {baitha|baithi} hoon."),
            ("WhereAreYouGoing", "Waiting, On The Way, !Sitting", "Abhi toh isi line mein hoon."),
            ("WhereAreYouGoing", "On The Way, Get Cash", "ATM ja {raha|rahi} hoon, cash khatam."),
            ("WhereAreYouGoing", "On The Way, Buy Food", "Khaana lene. Bhookh se haalat kharab hai!"),
            ("WhereAreYouGoing", "On The Way, Buy Drink", "Stall tak, kuch peene ke liye."),
            ("WhereAreYouGoing", "On The Way, Eat On Bench", "Us bench pe, baith ke {khaunga|khaungi}."),
            ("WhereAreYouGoing", "On The Way, Rest On Bench", "Kisi bench pe, thoda baithna hai."),
            ("WhereAreYouGoing", "On The Way, Look At Shop", "Shop dekhne, kuch naya aaya hoga."),
            ("WhereAreYouGoing", "On The Way, Go Shopping", "Shopping karne! Aaj paise hain jeb mein."),
            ("WhereAreYouGoing", "On The Way, Wait For Bus", "Bus stop. Bus nikal na jaye!"),
            ("WhereAreYouGoing", "Festival, Gather", "Mele mein! Chalo aap bhi."),
            ("WhereAreYouGoing", "Rain, Take Shelter", "Kahin bhi, jahan chhat ho!"),

            ("WhatIsHappening", "", "Kuch khaas nahi, normal din hai."),
            ("WhatIsHappening", "", "Yahan toh sab shaant hai."),
            ("WhatIsHappening", "Morning", "Subah ka time hai, log kaam pe nikal rahe hain."),
            ("WhatIsHappening", "Morning", "Abhi toh subah hui hai, dukaanein khul rahi hain."),
            ("WhatIsHappening", "Afternoon", "Dopahar hai, sab lunch dhoondh rahe hain."),
            ("WhatIsHappening", "Afternoon", "Kuch nahi, bas dopahar ki bheed hai."),
            ("WhatIsHappening", "Evening", "Shaam ho gayi, ab raunak badhegi."),
            ("WhatIsHappening", "Evening", "Office chhoot gaye, sab ghar ja rahe hain."),
            ("WhatIsHappening", "Night", "Itni raat mein kya hoga? Sab so rahe hain."),
            ("WhatIsHappening", "Rain", "Dekh nahi rahe? Baarish ho rahi hai!"),
            ("WhatIsHappening", "Rain", "Baarish! Umbrella laaye ho?"),
            ("WhatIsHappening", "Festival", "Mela laga hai! Khaana, music, sab kuch hai."),
            ("WhatIsHappening", "Festival, Senior", "Mela hai beta. Hamare zamane mein isse bhi bada lagta tha."),
            ("WhatIsHappening", "Explosion", "Dhamaka hua hai! Yahan se door raho!"),

            ("AboutYou", "", "Mera naam {name} hai. Yahin paas mein {rehta|rehti} hoon."),
            ("AboutYou", "", "{name}. Aur aap?"),
            ("AboutYou", "Student", "Main {name}, college mein {padhta|padhti} hoon. Exams aa rahe hain, mat poochho."),
            ("AboutYou", "Office Worker", "{name} naam hai. Office, ghar, office... yahi life hai."),
            ("AboutYou", "Tourist", "I'm {name}! Pehli baar {aaya|aayi} hoon yahan."),
            ("AboutYou", "Senior", "{name} naam hai beta. Chalis saal se isi mohalle mein {rehta|rehti} hoon."),
            ("AboutYou", "Has Job", "Main {name}. {job} mein kaam {karta|karti} hoon."),

            ("Unknown", "", "Sorry, samajh nahi aaya. Phir se bolo?"),
            ("Unknown", "", "Hmm... iska mujhe pata nahi."),
            ("Unknown", "Senior", "Zor se bolo beta, sunai nahi diya."),
            ("Unknown", "Going To Work", "Yaar, abhi time nahi hai. Kuch aur poochho."),

            ("Remark", "Walking, !With Friend", "Aaj weather accha hai."),
            ("Remark", "Walking, !With Friend", "Ghar pe light band ki thi ya nahi..."),
            ("Remark", "Walking, Morning", "Chai mil jaye toh din ban jaye."),
            ("Remark", "Walking, Evening", "Shaam ki walk ka alag hi maza hai."),
            ("Remark", "Walking, Night", "Bahut late ho gaya aaj."),
            ("Remark", "Walking, Student", "Assignment ki deadline kal hai, mar {gaya|gayi}!"),
            ("Remark", "Walking, Tourist", "Wow, kitni sundar jagah hai!"),
            ("Remark", "Walking, Senior", "Aaj kal traffic kitna badh gaya hai."),
            ("Remark", "Walking, With Friend", "{friend}, thoda dheere chalo na!"),
            ("Remark", "Walking, With Friend", "Haha, sach mein? Phir kya hua?"),
            ("Remark", "Accompanying", "Jaldi karo {friend}, aage bhi jaana hai."),
            ("Remark", "Going To Work", "Aaj phir late! Boss chhodega nahi."),
            ("Remark", "Walking, Hunger", "Koi khaane ka stall hai kya yahan?"),
            ("Remark", "Walking, Tiredness", "Uff, pair thak gaye."),
            ("Remark", "Walking, Thirst", "Yaar, paani pina hai."),
            ("Remark", "Waiting", "Kitni lambi line hai yaar."),
            ("Remark", "Waiting", "Bhaiya, jaldi karo!"),
            ("Remark", "Sitting", "Aah, ab aaram mila."),
            ("Remark", "Doing, Eat Standing", "Mmm, kya taste hai!"),
            ("Remark", "Doing, Eat On Bench", "Aaj khaana mast bana hai."),
            ("Remark", "Doing, Make A Call", "Haan haan, main raaste mein hoon!"),
            ("Remark", "Doing, Take Photo", "Ye wali Instagram pe jayegi."),
            ("Remark", "Doing, Look At Shop", "Itna mehenga? Rehne do."),
            ("Remark", "Doing, Wait For Bus", "Ye bus kab aayegi?"),
            ("Remark", "Doing, Search Pockets", "Wallet kahan gaya?"),
            ("Remark", "Talking", "Haan yaar, bilkul sahi baat."),
            ("Remark", "Talking", "Arre, tumhe pata hai kal kya hua?"),
            ("Remark", "Talking", "Nahi yaar, main nahi {maanta|maanti}!"),
            ("Remark", "Working", "Aaiye aaiye, sabse best rate!"),
            ("Remark", "Going Home", "Finally, ghar!"),
            ("Remark", "Rain, !Working", "Arre yaar, baarish!"),
            ("Remark", "Rain, !Working", "Umbrella bhool {gaya|gayi} main!"),
            ("Remark", "Festival, !Working", "Chalo chalo, mela dekhte hain!"),
            ("Remark", "Festival, Reacting", "Wohoo! Maza aa gaya!"),
            ("Remark", "Explosion", "Koi police ko phone karo!"),
            ("Remark", "Scared", "Bachao!"),

            ("Reaction", "Explosion", "Bhaago!"),
            ("Reaction", "Explosion", "Bachao!"),
            ("Reaction", "Explosion", "Hey bhagwan, ye kya tha?"),
            ("Reaction", "Rain", "Arre, baarish aa gayi!"),
            ("Reaction", "Rain", "Chalo chalo, bheeg jayenge!"),
            ("Reaction", "Festival", "Arre wah, mela!"),
            ("Reaction", "Festival", "Suno, music aa raha hai!")
        };

        // For activities that came later. AddNewLines gives them to assets that were made before.
        private static readonly (string Topic, string When, string Text)[] s_newLines =
        {
            ("WhatAreYouDoing", "Inside, Shop, Doing", "Shopping kar {raha|rahi} hoon, kuch accha mil jaye."),
            ("WhatAreYouDoing", "Inside, Shop", "Bas dekh {raha|rahi} hoon, kya kya naya aaya hai."),
            ("WhatAreYouDoing", "Inside, Cafe, Doing", "Kuch order karne {aaya|aayi} hoon, bhookh lagi hai."),
            ("WhatAreYouDoing", "Inside, Cafe, Sitting, Doing", "Aaram se kha {raha|rahi} hoon. Yahan ka khaana mast hai!"),
            ("WhatAreYouDoing", "Doing, Jog", "Jogging! Fit rehna hai na."),
            ("WhatAreYouDoing", "Doing, Drink On Bench", "Coffee pee {raha|rahi} hoon, aaram se baith ke."),
            ("WhatAreYouDoing", "Doing, Phone On Bench", "Reels dekh {raha|rahi} hoon, time pass."),
            ("WhatAreYouDoing", "On The Way, Eat Inside", "Kuch khaane ja {raha|rahi} hoon, bahut bhookh lagi hai."),
            ("WhatAreYouDoing", "On The Way, Get Takeaway", "Khaana pack karane ja {raha|rahi} hoon."),
            ("WhatAreYouDoing", "On The Way, Get Coffee", "Coffee lene ja {raha|rahi} hoon."),
            ("WhereAreYouGoing", "Inside, Doing", "Abhi toh kahin nahi, yahin andar hoon."),
            ("WhereAreYouGoing", "Doing, Jog", "Bas ek round laga ke wapas!"),
            ("WhereAreYouGoing", "On The Way, Eat Inside", "Restaurant. Aap bhi chalo!"),
            ("WhereAreYouGoing", "On The Way, Get Takeaway", "Khaana lene, phir kahin baith ke {khaunga|khaungi}."),
            ("WhereAreYouGoing", "On The Way, Get Coffee", "Coffee shop. Bina coffee ke dimaag nahi chalta."),
            ("WhereAreYouGoing", "On The Way, Drink On Bench", "Kisi bench pe, baith ke coffee {piyunga|piyungi}."),
            ("HowAreYou", "Doing, Jog", "Saans phool rahi hai, par maza aa raha hai!"),
            ("HowAreYou", "Inside, Cafe, Sitting, Doing", "Ekdum mast! Khaana aa gaya, aur kya chahiye."),
            ("Remark", "Inside, Shop", "Bhaiya, ye kitne ka hai?"),
            ("Remark", "Inside, Shop", "Isme doosra colour milega?"),
            ("Remark", "Inside, Cafe, Sitting", "Mmm, bahut tasty hai!"),
            ("Remark", "Inside, Cafe", "Ek coffee dena, cheeni kam."),
            ("Remark", "Working, Cafe", "Agla order kiska hai?"),
            ("Remark", "Doing, Jog", "Huff... bas ek round aur!")
        };

        private static readonly SpeechLines.Question s_sorry = new SpeechLines.Question { Topic = "Sorry", Text = "Sorry!", Words = "sorry, maaf, galti" };

        // For when someone is run into.
        private static readonly (string Topic, string When, string Text)[] s_bumpLines =
        {
            ("Bump", "Player Did It", "Arre! Dekh ke chalo!"),
            ("Bump", "Player Did It", "Oye, aaram se!"),
            ("Bump", "Player Did It", "Sorry sorry... arre, takra toh aap rahe ho!"),
            ("Bump", "Player Did It", "Bhai, aankhein kholo zara!"),
            ("Bump", "Player Did It, Student", "Bro, dekh ke yaar!"),
            ("Bump", "Player Did It, Tourist", "Oh! Careful please!"),
            ("Bump", "Player Did It, Going To Work", "Hato yaar, pehle hi late ho {raha|rahi} hoon!"),
            ("Bump", "Player Did It, Sitting", "Arre, main {baitha|baithi} hoon yahan!"),
            ("Bump", "Player Did It, Working", "Ji, thoda dhyaan se."),
            ("Bump", "Player Did It, With Friend", "Dekha {friend}? Kaise takra gaya!"),
            ("Bump", "Player Did It, Again, !First", "Phir se? Ye kya kar rahe ho?"),
            ("Bump", "Player Did It, Again, !First", "Arre, ek baar mein samajh nahi aata?"),
            ("Bump", "Player Did It, Angry, !First, !Again", "Pagal ho kya?!"),
            ("Bump", "Player Did It, Angry, !First, !Again", "Bas bahut ho gaya! Door raho mujhse!"),
            ("Bump", "Player Did It, Angry, !First, !Again, Senior", "Aaj kal ke bacche... tameez hi nahi hai!"),
            ("Bump", "Person Did It", "Oh sorry ji!"),
            ("Bump", "Person Did It", "Sorry, dhyaan nahi tha mera."),
            ("Bump", "Nearly", "Arre, aaram se bhaago!"),
            ("Bump", "Nearly", "Itni jaldi kahan ja rahe ho?"),
            ("Bump", "In The Way", "Excuse me, side please."),
            ("Bump", "In The Way", "Bhai, thoda hatna."),
            ("Bump", "In The Way, Senior", "Beta, zara raasta do."),
            ("Bump", "Each Other", "Sorry sorry!"),
            ("Bump", "Each Other", "Arre, dekh ke bhai!"),
            ("Bump", "Player Did It, Senior", "Beta, dekh ke chalo. Gir {jaunga|jaungi} main."),
            ("Sorry", "", "Koi baat nahi!"),
            ("Sorry", "", "It's okay, ho jaata hai."),
            ("Sorry", "Senior", "Koi baat nahi beta, bas dhyaan rakha karo.")
        };

        public static SpeechLines LoadOrCreate(string folder)
        {
            string path = $"{folder}/Speech.asset";
            var speech = AssetDatabase.LoadAssetAtPath<SpeechLines>(path);
            if (speech != null)
                return speech;

            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            speech = Create();
            AssetDatabase.CreateAsset(speech, path);
            AssetDatabase.SaveAssets();
            return speech;
        }

        internal static SpeechLines Create()
        {
            var speech = ScriptableObject.CreateInstance<SpeechLines>();
            foreach ((string topic, string text, string words) in s_questions)
                speech.Questions.Add(new SpeechLines.Question { Topic = topic, Text = text, Words = words });
            foreach ((string topic, string when, string text) in s_lines)
                speech.Lines.Add(new SpeechLines.Line { Topic = topic, When = when, Text = text });
            Add(speech, s_newLines);
            Add(speech, s_bumpLines);
            speech.Questions.Add(s_sorry);
            return speech;
        }

        /// <summary>Gives lines that were made with an older version what came later. Returns how many were added.</summary>
        public static int AddNewLines(SpeechLines speech)
        {
            // Without our first line they are the user's own, perhaps in another language.
            if (!speech.Lines.Exists(line => line.Text == s_lines[0].Text))
                return 0;
            int before = speech.Lines.Count;
            Undo.RecordObject(speech, "Add Speech Lines");
            if (!speech.Lines.Exists(line => (line.When ?? "").Contains("Inside")))
                Add(speech, s_newLines);
            if (!speech.Lines.Exists(line => line.Topic == SpeechLines.Bump))
            {
                Add(speech, s_bumpLines);
                speech.Questions.Add(s_sorry);
            }
            EditorUtility.SetDirty(speech);
            return speech.Lines.Count - before;
        }

        private static void Add(SpeechLines speech, (string Topic, string When, string Text)[] lines)
        {
            foreach ((string topic, string when, string text) in lines)
                speech.Lines.Add(new SpeechLines.Line { Topic = topic, When = when, Text = text });
        }
    }
}
