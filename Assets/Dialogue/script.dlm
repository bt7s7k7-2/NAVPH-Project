////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
// Common state
////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

ON INIT
    public interface IContext {
        void ChangeReputation(ref int reputation, int delta);
        void NotifyFlagChange();
        void StartPuzzle(string name);
    }

STATE s_reputation DEFAULT (int)100
ON INIT private const int MINOR_SNITCH_PENALTY = -25;
ON INIT private const int MEDIUM_SNITCH_PENALTY = -50;
ON INIT private const int MAJOR_SNITCH_PENALTY = -75;




////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
// Intro
////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

STATE s_teddy_broken DEFAULT (bool)false

npc_teddy:
    IF s_teddy_broken {
        c_teddy \ “...”
        HALT
    }

    // You spawn in your room, you know it’s yours even though you never seen it before. You walk around, check things out. Once you interact with the teddy:  [its your only option to interact with him, can’t interact with anything else before
    c_teddy
    \ “There you are.” /T4/
    \ “I know it’s a lot, but there are some things you need to know.” /T1/
    \ “Don’t talk too much about other people. Don’t share what they tell you. Secrets are dangerous here.” /T2/
    \ “If you do... snitches get stitches.” /T3/

    c_player
    \ “...” /U9/

    c_notImplemented
    \ [Teddy seems nervous, the room starts trembling/or weird noises start to fill the room]
    \ [A giant hand starts reaching towards teddy.]

    c_teddy
    \ “You’re not supposed to be alone with the seams... that’s why they made me.” /T1/

    c_notImplemented
    \ [The hand pulls out teddys voice box, core, and sees its mouth shut. You remain silent the whole time, as you’re still so confused.]
    \ [Doors to the room slowly creak open, light shines through them.]

    RUN s_teddy_broken = true
    RUN ctx.NotifyFlagChange()

    HALT

    // You can freely choose if you want to go out now or however you want, you can now interact with items, such as taking scissors, needle, thread. Or try interacting with the sewing machine in which you can’t make anything yet- reason: it gives advantage to a more interested person that takes their time to check things out, as they’ll have it easier to find it when they need it

    // When you go out, fade in to black and fade out to color/background of the outside
    // You spawn in front of your house, house split to almost half on the left side of the screen, so you can’t see behind the house.
    // On the right side of your screen, you see an npc, so you automatically go to them, and interact with them.




////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
// NPC 2: Jar
////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

STATE s_jar_received DEFAULT (bool)false
STATE s_jar_sorted DEFAULT (bool)false
STATE s_jar_sorted_incorrectly DEFAULT (bool)false
STATE s_jar_buttons_stolen DEFAULT (bool)false
STATE s_jar_story_finished DEFAULT (bool)false

npc_jar:
    IF s_jar_story_finished {
        c_jar
        \ “...” /J1/
        HALT
    }

    IF s_jar_sorted {
        GOTO after_jar_sorted
    }

    IF s_jar_received {
        c_jar
        \ “What are you waiting for?” /J1/
        \ “I gave you a task. Do it.” /J5/
        HALT
    }

    c_player
    \ “hey...” /U5/
    c_jar
    \ “oh you’re here, finally.” /J2/
    \ “You need to help me with this.” /J4/
    \ “I fucking hate buttons with two holes.” /J3/
    \ “They remind me of my ex.” /J5/
    \ “That fucking asshole kept stealing my buttons to buy crack, can you believe it!?” /J1/
    c_player
    \ “...” /U8/
    c_jar
    \ “No time. I have things to do.” /J5/
    \ “Sort this jar of buttons.” /J4/
    \ “Only buttons with four holes.” /J3/
    \ “Go home. Sort them.” /J4/


    CHOICE {
        c_player * “Oh okay... sorry that happened to you?” /U6/
        c_jar \ “Yeah yeah... here” /J5/
        // (Hands you the jar- put to inventory)
        BREAK


        c_player * “Do you want me to do it right now?” /U6/
        c_jar \ “no, yesterday.” /J3/
        // (Hands you the jar- put to inventory)
        BREAK


        c_player * “Okay... I have some questions first. Why, where and what am I?” /U6/
        c_jar \ “so many useless questions. Just do what I told you to do. Here.” /J4/
        // (Hands you the jar- put to inventory)
        BREAK
    }

    c_jar
    \ [He hands you a jar filled with buttons.]

    c_player
    \ [You put the jar in your inventory.]
    RUN s_jar_received = true
    RUN ctx.NotifyFlagChange()

    HALT

    // You go home, and interact with the table by your bed. The screen fades out the same way it does when entering and leaving house. [every time unless I write otherwise] A smaller screen shows up, bordered black all around, showing the table from upper view. You press “I” for inventory, pick the jar, left click use, it shows on the table. Same with buttons. To open the jar you spin the lid off with your mouse( left mouse button hold). You spill the jar with your mouse (left mouse button), by dragging it to the main area. The buttons spill evenly on the table. You drag the ones that match the wishes of Jar. The buttons are confusing, sometimes they change in your hold and make a sound with it or they slip out of your hold. They could slip out when you hold them wrong, for example when you hold it by the outer of the button, hold it by the center for it to not fall off. Once you sorted them, you put the remaining ones in your inventory by pressing “E” put to inventory. You close the jar also by pressing “E”.
    // After that, you go out of your house, and hand Jar the jar of buttons.
    // you interact with Jar

after_jar_sorted:
    CHOICE {
        c_player * *never mind* /U3/
        // if you know u made a mistake, you can just say never mind and go back or do whatever.
        HALT


        c_player * *give jar of buttons* /U3/
    }

    IF s_jar_sorted_incorrectly {
        // <if you sort the buttons wrong and give him unwanted ones:>
        c_jar
        \ “You really thought I wouldn’t notice? Fix it.” /J3/
        HALT
    }

    IF s_jar_buttons_stolen {
        // <if you sort the buttons wrong and keep one of the buttons he wanted:>
        c_jar
        \ “You thief! There’s one missing. Do you know how expensive they are? Give me that! /J1/
        \ *takes the buttons you stole*
    }

    // <if you do it right:>
    c_jar
    \ “Finally. At least they picked someone capable.” /J4/
    \ “Keep the rest of the buttons. I don’t want to see them again” /J2/
    c_player
    \ “Capable? What do you mean by that?” /U6/
    c_jar
    \ “...” /J1/
    // Doesn’t respond
    RUN s_jar_story_finished = true
    RUN ctx.NotifyFlagChange()
    HALT




////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
// NPC 2: Pin
////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

STATE s_pin_quest_given DEFAULT (bool)false
STATE s_pin_ear_retrieved DEFAULT (bool)false
STATE s_pin_story_finished DEFAULT (bool)false

npc_pin:
    IF s_pin_story_finished {
        c_pin
        \ “...”
        HALT
    }

    IF s_pin_ear_retrieved {
        GOTO after_ear_retrieved
    }

    IF s_pin_quest_given {
        c_pin
        \ “What's up? You are working on it, I hope?” /J1/
        \ “Don’t take too long please.” /J5/
        HALT
    }

    // After that, you can go further and talk with another npc, Pin, the bunny with one ear. Once you interact with him:
    c_pin
    \ “Oh you’re the new one.”
    \ “Jar already put you to work huh?”
    \ “Listen... I need some help too.”
    c_player
    \ “This is getting ridiculous... I can help you, but in exchange for some information.”
    c_pin
    \ “I’ll see what I can tell you, I’m still not too sure.”
    \ “Anyways, I lost my ear a long time ago.”
    \ “There’s a piece of fabric in one of these bushes, I don’t remember exactly in which one, so you’ll have to check a few.”
    \ “It should be the same size as the ear I have.”
    \ “Cut it and sew it. Then bring it back to me. I’ll fill it myself.”
    c_player
    \ “What exactly happened to your ear if I may ask?”
    c_pin
    \ “Someone couldn’t keep their mouth shut.”
    \ “Only if I knew before, things could’ve been easier. I wouldn’t have to do something I still regret. I wish to tell you more, but in this place, one can never know.”
    c_player
    \ “Interesting... I’ll go look for the fabric then.”
    c_pin
    \ “Thank you. Don’t take too long please.”
    \ “Also, just so you don’t forget the shape of my ear, here’s a photo of myself, I haven’t changed much.”

    RUN s_pin_quest_given = true
    RUN ctx.NotifyFlagChange()

    HALT
    // You may now go and check the bushes one by one. You do so by walking completely in front of a bush, an “E” should appear once you’re close enough. Just press it and it either tells you “nothing here” or “found fabric!”. If we have time we can also put an easter egg in one of these bushes, or something secret that hints at lore.
    // once you have the fabric, you go back to your house. There, you can take the scissors on the wall if you haven’t taken them already, and sit behind the table with the sewing machine. The puzzle opens, you cut the fabric based on the photo Pin gave you. On the left side puzzle box, you cut the fabric using scissors you had in your room. You follow the shape you want while holding the scissors. Doesn’t have to be perfect. In the right side of the puzzle, you placed the photo of Pin that he gave to you.
    // Once that’s done, your screen changes to another puzzle layout, where you see your cutouts on the left side, and a sewing machine on the right side. You move the fabric from the left side to the right side, and start sewing the two pieces together. You do so by holding your left mouse button on the fabric and moving it under the sewing machine, while trying to stay near the edges of the fabrics, but leave out the bottom, that’s the hole Pin will use for filling the ear. And don't forget to sew on a pink patch of fabric somewhere, just like on the other ear. The player can choose where they put it. You can find that piece of fabric hidden somewhere in your room, it happens to be the exact color as Pins patch on the other ear!
    // After that, you can go back to Pin and give him his ear.

after_ear_retrieved:
    c_player
    CHOICE {
        * *nevermind*
        HALT

        * *give ear*
    }
    c_pin
    \ “You did it clean. Most don’t.”
    c_player
    \ “Thank you, i guess?”
    c_pin
    \”I’m sure you’ll be useful here. Jar was also satisfied, right?”
    \ “He has a more difficult personality than me, however, you still made it.”
    \ “He talks a lot, doesn’t he?”
    CHOICE {
        c_player * “Honestly, yeah. He was pretty difficult.”
        c_pin \ “I know, right. What did he tell you? I heard some things... and let’s say I’m a bit worried about his well-being.”

        CHOICE {
            c_player * “Yeah, I’m a bit worried too... he talked a lot about his ex. Is there anything I can do to help him?”
            WITH EFFECT ctx.ChangeReputation(ref s_reputation, MINOR_SNITCH_PENALTY)
            GROUP pin_reattach_ear_cutscene {
                c_notImplemented
                \ [Pin completed filling his ear. He was just holding the ear you made for him until now, inspecting it or just waving it around. Right now, Pin starts putting his ear onto his head. He takes out a needle and a thread, and starts sewing it onto his head himself.]
                \ [There is blood dripping across his face, yet he doesn’t make a single sound nor face.]
            }

            c_pin \ “You can tell me more, I’ll help him.”
            BREAK


            c_player * “Worried? About what? He seemed pretty fine to me.”
            CALL pin_reattach_ear_cutscene
            c_pin \ “He is fine, it’s just that he still didn’t get over a few things... i heard. I just want to know a bit more about that, I really want to help him as a friend.”
            BREAK


            c_player * “He didn’t say anything important, I’m sure he’s fine.”
            CALL pin_reattach_ear_cutscene
            c_pin \ “Oh really? I feel like there’s something you don’t want to tell me... do you not trust me? You know you can tell me, Jar won’t mind.”
            BREAK
        }
        BREAK


        c_player * “I wouldn’t say so.”
        c_pin
        \ “Haha, yeah, that was a joke.”
        \ “We always joke about each other, we’re pretty good friends.”
        \ “What did you two talk about?”

        CHOICE {
            c_player * “I didn’t think you two would be friends.”

            CALL pin_reattach_ear_cutscene

            c_pin
            \ “Why not? What makes us so different?”
            \ “Honestly, I think we’re pretty similar, but of course, Jar’s pretty unique in his own way... sometimes, it’s hard to understand him. I would like to know a bit more about him, so that I can understand him better. He always felt more comfortable sharing with strangers.”
            BREAK


            c_player * “Nothing in particular, just mentioned some things about his ex.”
            WITH EFFECT ctx.ChangeReputation(ref s_reputation, MINOR_SNITCH_PENALTY)
            CALL pin_reattach_ear_cutscene

            c_pin \ “Yeah he didn’t change a single bit, i see. What more did he tell you? I just want to know if his problems are still the same.”
            BREAK


            c_player * “He seems to talk a lot about his hate for two-hole buttons and how it’s related to his ex... but you already know, right?”
            WITH EFFECT ctx.ChangeReputation(ref s_reputation, MINOR_SNITCH_PENALTY)
            CALL pin_reattach_ear_cutscene

            c_pin \ “Ah, classic. His ex was... something. Did he tell you exactly what happened? I need to make sure you’re on the same page as me, so i don’t accidentally spill out something I shouldn’t.”
            BREAK
        }
        BREAK


        c_player * “The task he gave me wasn’t so difficult.”
        c_pin \ “Oh yeah, he definitely didn’t want to put that much pressure on you since you’re new. I hope he didn’t bother you with any of his personal problems though, did he?”
        CHOICE {
            c_player * “Oh, no, he really didn’t bother me, don’t worry about that.”
            CALL pin_reattach_ear_cutscene
            c_pin \ “You sure? You can talk to me.”
            BREAK


            c_player * “It didn’t bother me, but he mentioned a few questionable things about his ex.”
            WITH EFFECT ctx.ChangeReputation(ref s_reputation, MINOR_SNITCH_PENALTY)
            CALL pin_reattach_ear_cutscene
            c_pin \ “Questionable things? Like what?”
            BREAK


            c_player * “It didn’t bother me, but I can’t stop feeling bad about what happened to him.”
            CALL pin_reattach_ear_cutscene
            c_pin \ “Oh yeah, he went through a lot. Maybe you can tell me more of what he told you, so that we’re on the same page... and maybe think about how to help him overcome this.”
            BREAK
        }
        BREAK
    }

    // <for all of these, you get the same three options:>

    CHOICE {
        c_player
        * “Well, he told me that his hatred for buttons with two holes comes from his past. He dated someone who used to steal these buttons from him, just to buy some crack i think.”
        WITH EFFECT ctx.ChangeReputation(ref s_reputation, MEDIUM_SNITCH_PENALTY)
        c_player
        \ “He seemed pretty stressed about it. Seems like he’s still paranoid about someone stealing his buttons.”
        c_pin
        \ “Yeah, that sounds just like him. Thank you for telling me this, it’s really important to me to be able to help my friend.”
        \ “Oh and as for some information for you, Zip might need some help too.”
        \ “In exchange he’ll give a good word about you to someone important, someone that can actually help you.”
        BREAK


        c_player * “He didn’t go much into detail... All he talked about was just how his ex used to steal his buttons.”
        WITH EFFECT ctx.ChangeReputation(ref s_reputation, MEDIUM_SNITCH_PENALTY)
        c_pin
        \ “That’s all? I see. Thank you.”
        \ “Oh and as for some information for you, Zip might need some help too.”
        \ “In exchange he’ll give a good word about you to someone important, someone that can actually help you.”
        BREAK


        c_player * “... I won’t go into detail. It’s not important."
        c_pin
        \ “You’re new, you’re careful. That’s okay.”
        \ “Oh and as for some information for you, Zip might need some help too.”
        \ “In exchange he’ll give a good word about you to someone important, someone that can actually help you.”
        BREAK
    }

    c_notImplemented
    \ [Pin finished sewing on his ear. You didn’t dare to say a thing.]

    RUN s_pin_story_finished = true
    RUN ctx.NotifyFlagChange()
    HALT

    // Right now, you can go further in the world if you want.
    // As you go further, you seem to notice another creature, standing in a field, looking sad. If you decide to approach him:




////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
// NPC 3: ZIP
////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

STATE s_zip_story_finished DEFAULT (bool)false
STATE s_zip_puzzle_solved DEFAULT (bool)false

npc_zip:
    IF s_zip_story_finished {
        c_zip
        \ “...”
        HALT
    }

    IF s_zip_puzzle_solved {
        GOTO after_zip_puzzle
    }

    c_zip
    \ “Hey... would you mind helping me? I heard about you. You’re new, right?”
    c_player
    \ “Yeah... someone said you might be able to point me in the right direction.”
    c_zip
    \ “I can... but only if you help me first. Please.”
    \ “My zipper’s been stuck for a while and I can’t get it open. I already tried everything.”
    \ “There’s a manual that came with it, but I don’t understand any of it. Maybe you’ll have better luck.”
    c_player
    \ “I can try.”
    c_zip
    \ “Please be careful... it feels connected to everything.”

    c_player
    \ [You lower down to Zip’s level and inspect his stuck zipper.]
    \

    RUN ctx.StartPuzzle("Stuck Zipper")
    HALT

    // You lower down to Zip’s level, and inspect his stuck zipper while trying to figure out the manual’s step-by-step guide to unstucking this zipper. In the puzzle, tha manual is on the left side of the puzzle. You can flip through it’s pages where each step is shown with a simple drawing. The first page shows arrows that seem to be spinning/going in circles. You follow this step on the right side of the puzzle, where Zip is waiting for you to start your first step. You hold the left mouse button on Zip’s zipper and pull it in circles, as shown in the manual.
    // idea: theres also a small number at the bottom of the page, but it doesn’t seem to be the pages number. It’s supposed to be the amount of times you’re supposed to make the shown move.
    // after you’ve done the first step, you flip the page of the manual, and do what is shown. Same with each step, there’s four steps in total. With each step, you manage to get the zipper lower and lower, unstucking it. To make this harder, with each wrong move, you get punished. Zip’s nerves are connected to the zipper. He twitches whenever you make the wrong move. Make three wrong moves and the zipper tears all the way down, spilling Zip's fillings and insides. When they spill, you have to stuff them back into Zip.
    // Once you’re done with this, Zip thanks you:

after_zip_puzzle:
    c_zip
    \ “Thank you... I really thought I’d stay like this forever.”
    \ “I wanted to change my old filling. It was getting heavy. Now I finally can.”
    c_player
    \ “You seemed fine with the old one.”
    c_zip
    \ “No I didn’t. You don’t have to say that.”
    \ “Pin told me I looked like I was pulled out of the trash. And Pin doesn’t really say things he doesn’t mean.”
    c_player
    \ “How can you know? He seemed... a bit off to me.”
    c_zip
    \ “What do you mean by that?”
    CHOICE {
        c_player * “Oh, no, I didn’t mean it like that.”
        c_zip \ “Okay... good. People already tell me I trust too easily.”
        BREAK


        c_player * “I don’t mean anything bad... I just got a strange feeling from him.”
        c_zip \ “A strange feeling? Pin’s one of the few who still talks to me. Please don’t make me start doubting him too.”
        BREAK


        c_player * “In the middle of talking he just started sewing the new ear onto himself. He didn’t even flinch.”
        WITH EFFECT ctx.ChangeReputation(ref s_reputation, MINOR_SNITCH_PENALTY)
        c_zip \ “He sewed it on right in front of you? ... He used to hate needles. I didn’t know he changed that much.”
        BREAK
    }

    c_zip
    \ “He’s been acting different lately. Quieter. Then suddenly too interested in what other people say.”
    \ “Did he ask you about me? Or about Jar?”

    CHOICE {
        c_player * “He asked a few things about Jar.”
        WITH EFFECT ctx.ChangeReputation(ref s_reputation, MINOR_SNITCH_PENALTY)
        c_zip \ “I knew it... he always gets like this when he’s worried. What exactly did he want to know?”
        BREAK


        c_player * “He mostly just wanted the ear fixed.”
        WITH EFFECT ctx.ChangeReputation(ref s_reputation, MINOR_SNITCH_PENALTY)
        c_zip \ “Really? That doesn’t sound like him. He usually asks more.”
        BREAK


        c_player * “I’d rather not get into what we talked about.”
        c_zip \ “Okay. I won’t force you. I just... I don’t have many people left who are honest with me.”
        BREAK
    }

    c_zip
    \ “If he said anything about me looking bad, or about my filling, or about how I trust people too much... you can tell me.”
    \ “I won’t be mad. I just need to know if he’s still my friend or if he’s already decided I’m too far gone.”

    c_player
    CHOICE {
        * “He didn’t say anything bad about you, we mostly talked about Jar. He wanted to know everything, but didn’t say much about himself.”
        WITH EFFECT ctx.ChangeReputation(ref s_reputation, MINOR_SNITCH_PENALTY)
        c_zip \ “He talked about himself much more before.”
        c_player \ “Actually? He really doesn’t seem to be type. He barely even told me how he lost the ear.”
        c_zip \ “Oh yes the ear... He always mentions it, never actually tells why. Maybe he told you more, please let me know... I feel pushed away.”
        c_player \ “He mentioned that someone used his words against him, and that he regrets it so much because he wouldn’t have to do something that he’s done I think.”
        c_zip \ “That’s all? I did know this, but I feel better now, knowing that he doesn’t tell anything more to anyone. Thank you anyways.
        BREAK


        * “He only asked about Jar, nothing important though.”
        c_zip \ “Are you sure?”
        c_player \ “Yes, I’m sure.”
        c_zip \ “Alright then...”
        BREAK


        * “I really don’t want to repeat someone else’s words.”
        c_zip \ “... Alright. You’re probably right not to. I’ll just have to hope that you’re telling the truth. I really wouldn’t be able to talk to Pin anymore if he talked badly about me.”
        c_player \ “Trust me.”
        c_zip \ “I’ll try.”
        BREAK
    }

    c_zip
    \ “Also... you needed help with your teddy, right?”
    c_player
    \ “Yes... how did you know? I haven’t told anyone about Teddy yet.”
    c_zip
    \ “Trust me, we know.”
    \ “And I know someone who might be able to help you a bit more.”
    \ “But before you go... there’s something else.”
    \ “Pin hides things around here. Around me. He thinks I don’t notice.”
    \ “There’s a box he keeps near the tall grass behind me. Full of voiceboxes. He collects them.”
    \ “He never tells anyone. But... if you ever need one... you should look.”
    \ “Just don’t tell him I said anything.”
    c_player
    \ “Why are you telling me this?”
    c_zip
    \ “Because you helped me. And because I’m tired of pretending I don’t see what he does.”
    \ “Go further after that. You’ll see Loom. He’s already waiting for you in the forest. Don’t be scared of him.”
    c_player
    \ “Scared? Why would I be scared?”
    c_zip
    \ “Even I don’t feel completely safe around him... He looks innocent, but he might be a bit... different.”
    \ “But don’t worry. He’ll probably like you more than he likes me.”

    RUN s_zip_story_finished = true
    RUN ctx.NotifyFlagChange()

    HALT

    // After this conversation, you can either go find a box of voiceboxes somewhere around Zip, or go further as Zip told you. You can find the voiceboxes anytime after he told you about them, but when you’ll be fixing your teddy, the game will tell you that you’re still missing a piece. When you go further, you see Loom standing there in a dark forest, almost blending in. Once you interact with him:




////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
// NPC 4: Loom
////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

STATE s_loom_quest_given DEFAULT (bool)false
STATE s_eye_retrieved DEFAULT (bool)false
STATE s_loom_story_finished DEFAULT (bool)false
ON INIT public enum VoiceBoxState { Normal, Missing, Replaced }
STATE s_player_voice DEFAULT (VoiceBoxState)VoiceBoxState.Normal
STATE s_teddy_right_voice_box DEFAULT (bool)false

npc_loom:
    IF s_loom_story_finished {
        c_loom \ “...”
        HALT
    }

    IF s_loom_quest_given {
        GOTO after_eye_retrieved
    }

    c_notImplemented
    \ [The reputation mechanic is not implemented yet.]
    \ [Decide if you have snitched.]

    c_player
    CHOICE {
        * Didn't snitch.
        WITH EFFECT s_player_voice = VoiceBoxState.Normal
        * Snitched.
        WITH EFFECT s_player_voice = VoiceBoxState.Missing
        * Snitched, but replaced voicebox.
        WITH EFFECT s_player_voice = VoiceBoxState.Replaced
    }

    RUN ctx.NotifyFlagChange()

    IF s_player_voice is not VoiceBoxState.Missing {
        // <Loom part if you didn’t snitch:>

        c_player
        \ “Hey, you must be Loom, right?”

        IF s_player_voice is VoiceBoxState.Normal {
            c_loom
            \ “That’s right. Who else would I be?”
        } ELSE {
            c_loom
            \ “You’re the one who talked too much, I can hear it in your voice.”
            \ “And who else would I be?”
        }

        c_player
        \ “... One can never know here.”
        c_loom
        \ “True, I see your point. However, you still asked that question with my name, so you had at least a feeling, right?
        c_player
        \ “...yes, i guess I did have a feeling.”
        c_loom
        \ “I’m curious, what made you have that feeling? Does my name fit my looks? Did someone describe me to you? There’s always a reason for something here.”

        c_player
        CHOICE {
            * “I guess your looks?”
            * “Zip told me... about your vibe, which fits.”
            * “Nothing in particular, you’re just the first person I saw.”
        }

        c_loom
        \ “Is that so? Alright then.”
        \ “As you might already expect, I need you to do me a favor.”
        \ “In return, I’ll take you to a different place. Some things work differently there. You have to keep it a secret, though. I haven’t taken anyone there yet, you’re lucky you have Teddy.”
        \ “Without him, it would be much harder for you.”
        c_player
        \ “Not sure I know what you mean by that, but alright, I’m in.”
        c_loom
        \ “After some time, I stopped seeing the truth. It’s only my right eye, which was also the most useful, so one will be enough. Some will feel different, so I expect you to know which will be the right one.”
        \ “Continue further into the forest. You’ll see them.”
    } ELSE {
        // <Loom part if you snitch, you have to win Loom since he doesn’t trust you now. If you choose to find something Loom likes, which is a flower that he has all around him. You remember you have the same one in front of your house. The conversation does change a little bit. You can’t talk.>
        c_player
        \ [You approach Loom. You cannot speak.]
        \ “...”
        c_loom
        \ “You’re the one who talked too much.”
        \ “I can see it. Your throat is empty.”
        \ “Most people like you just disappear after that.”
        \ “... But you’re still here.”
        // He notices the flower in your hand.
        c_loom
        \ “That flower.”
        \ “You seem to notice things others don’t. That’s special nowadays...”
        // He slowly takes the flower from you and holds it.
        c_player
        \ “...”
        c_loom
        \ “Fine.”
        \ “I’ll accept this instead of a voice.”
        \ “But don’t think this makes us friends. It just means I’m willing to use you.”
        \ “In return, I’ll take you to a different place. Some things work differently there. You have to keep it a secret, though. I haven’t taken anyone there yet, you’re lucky you have Teddy.”
        \ “Without him, it would be much harder for you.”
        c_player
        \ “...”
        c_loom
        \ “Right, you need to know what I want from you.”
        \ “After some time, I stopped seeing the truth. It’s only my right eye, which was also the most useful, so one will be enough. Some will feel different, so I expect you to know which will be the right one.”
        \ “Continue further into the forest. You’ll see them.”
    }

    RUN s_loom_quest_given = true
    RUN s_eye_retrieved = true
    RUN ctx.NotifyFlagChange()

    HALT

    // You follow Loom's not-really-specific instructions. You stop once you see it. You see three hanged plushies, looking kind of similar to Loom. Once you move closer, you can interact with each of them one by one. If you interact with one, a wide puzzle screen shows up at first, where you can inspect the plush’s face/eyes. If you pick a plush with different button eye, you get crushed by the plush. Once you find a plush with one eye same as Looms, you can confirm your plush selection. Another screen then pops up, showing you a side view of the plush’s face, with its button eyes slightly hanging off its face. You notice that some are connected to the hanging rope instead of the face. You have to cut the threads that are connected to the face only. Cutting any other thread will result in you being crushed by the hanging plush, “killing you”. You respawn next to Loom again if you get crushed and have to go again. You don’t have to talk to Loom again if you got crushed.
    // after you get the right button eye for Loom, you can go talk to him:

after_eye_retrieved:
    CHOICE {
        * *nevermind*
        HALT

        * *give eye*
    }

    IF s_player_voice is not VoiceBoxState.Missing {
        c_loom
        \ “You did well. I had my doubts.”
        \ “We have to go. The place won’t be there forever.”
    } ELSE {
        c_loom
        \ “You did better than I expected for someone with no voice.”
        \ “We have to go. The place won’t be there forever.”
    }

    c_notImplemented
    \ [You follow Loom, back to your front yard. You thought you’ll go further back, but it doesn’t seem so. You don’t know why you’re here and why would that place Loom talked about be here.]
    \ [You follow him into the backyard.]

    c_loom
    \ “Here. Come with me.”
    \ “Be careful down there and stay close to me. We’ll try to avoid problems.”

    IF s_player_voice is not VoiceBoxState.Missing {
        c_player
        \ “Down where? What are you talking about?”
        c_loom
        \ “Down here. Under the last button in the button path. Someone I know will be there to help you.”
    } ELSE {
        c_loom
        \ “Here. Come with me.”
        \ “Be careful down there and stay close to me. We’ll try to avoid problems.”
        \ “Under the last button in the button path. Someone I know will be there to help you.”
    }

    c_notImplemented
    \ [You follow Loom down the hole. It looks like the sewers down there. Sewers with small stalls/shops. Loom stops in front of the first stall.]

    IF s_player_voice is not VoiceBoxState.Missing {
        c_shopkeeper
        \ “Long time no see, bud. Is this her?”
        c_loom
        \ “Yes.. You have them, right?
        c_shopkeeper
        \ “Of course I do. I prepared them earlier just for you. Although I’m not too sure about them. None of them are perfect anymore. They all match Teddy, however, things have been different in the pit.”
        c_loom
        \ “Should be fine. I have a good feeling about them today. Let’s hope she makes the right choice.”
        c_player
        \ “I really don’t understand what you’re talking about...”
        c_shopkeeper
        \ “It will be fine, trust.”
        \ “Pick the one of these cores, that you feel the most connected to, while also keeping in mind Teddy’s looks. You know him, so it shouldn’t be a problem, right?”
    } ELSE {
        c_shopkeeper
        \ “Long time no see, bud. You bought the quiet one, right?”
        c_loom
        \ “She still managed to get me what I needed. You have them, right?
        c_shopkeeper
        \ “Interesting. Most of them give up after snitching.”
        \ “And of course I have them. I prepared them earlier just for you. Although I’m not too sure about them. None of them are perfect anymore. They all match Teddy, however, things have been different in the pit.”
        c_loom
        \ “Should be fine. I have a good feeling about them today. Let’s hope she makes the right choice.”
        c_shopkeeper
        \ “Pick the one of these cores, that you feel the most connected to, while also keeping in mind Teddy’s looks. You know him, so it shouldn’t be a problem, right?”
    }

    // ??? shows you a box full of plush cores. Once you interact with it, puzzle pop up shows up, with three cores in it. You have to pick the one that resembles Teddy the most. The problem the player maybe doesn’t realize is, that none look perfectly similar to Teddy. The one that does, has something else that it shouldn’t have. You think that will be okay. So you pick that one. The screen asks you if you’re sure once. Once you commit, you can’t go back. Every core will have the same result of Teddy turning into a monster.

    c_notImplemented
    \ [The puzzle is not connected, choose if you have picked the right voice box.]
    CHOICE {
        * Right.
        WITH EFFECT s_teddy_right_voice_box = true
        * Wrong.
        WITH EFFECT s_teddy_right_voice_box = false
    }

    RUN ctx.NotifyFlagChange()

    IF s_player_voice is not VoiceBoxState.Missing {
        c_loom
        \ “I feel like you’ve made the right choice.”
        c_player
        \ “Me too, I hope...”
        c_loom
        \ “Thanks, guy. I knew I could count on you. Teddy was someone for me too.”
        c_shopkeeper
        \ “With pleasure. Let me know if you need anything else. Both of you.”
    } ELSE {
        c_loom
        \ “I feel like you’ve made the right choice.”
        \ “Also, thanks, guy. I knew I could count on you. Teddy was someone for me too.”
        c_shopkeeper
        \ “With pleasure. Let me know if you need anything else. Both of you.”
        \ “And make sure to check in here once in a while, I do find voiceboxes too sometimes.”
    }

    c_notImplemented
    \ [Loom starts walking towards the ladder up so you follow him. Both of you are now up, by the back of your house.]

    IF s_player_voice is not VoiceBoxState.Missing {
        c_player
        \ “Thank you for helping me... I thought I’ll never fix Teddy. No one else was willing.”
        c_loom
        \ “No need to thank me. I want Teddy to feel complete too.”
        c_player
        \ “About that, the two of you knew each other? How? I can’t remember ever being here. Teddy is my childhood plushie.”
        c_loom
        \ “You still don’t know?”
        c_player
        \ “No... ?”
        c_loom
        \ “...”
        \ “I’ll just say that you were chosen by her. Many were chosen. Many left us. That’s all you need to know for now. I believe Teddy will tell you much more once you fix him. So don’t waste your time with me, I have a feeling we’ll meet again.”
        c_player
        \ “...Thank you. I hope so.”
    } ELSE {
        c_player
        \ “...”
        c_loom
        \ “I guess you want to thank me? No need for that.. I want Teddy to feel complete too.”
        c_player
        \ “...”
        c_loom
        \ “You still don’t know?”
        c_player
        \ “...”
        c_loom
        \ “...”
        \ “I’ll just say that you were chosen by her. Many were chosen. Many left us. That’s all you need to know for now. I believe Teddy will tell you much more once you fix him. So don’t waste your time with me, I have a feeling we’ll meet again.”
        c_player
        \ “...”
    }

    RUN s_loom_story_finished = true
    RUN ctx.NotifyFlagChange()

    HALT




////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
// Conclusion
////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

    // After this conversation, you go inside your house. You take your scissors and thread. Once you interact with teddy, which is sitting on the bed on the same place as before. Puzzle screen pops up, you select which item you want to put in first. You stuff the items one by one into Teddy. Once that’s done, you take the needle and thread to sew him back up. For a bit, nothing happens. After a bit, you start to hear strange sounds of ripping fabric and snipping scissors. You look at Teddy. He is transforming into a monster. He seems to be in pain, his last words are based on the route you picked:
after_teddy_repaired:
    IF s_player_voice is VoiceBoxState.Normal {
        IF s_teddy_right_voice_box {
            // <You didn’t snitch + Picked right voicebox:>
            c_teddy
            \ “Quiet mouth. Right voice.”
            \ “They’re going to have a harder time deciding.”
        } ELSE {
            // <You didn’t snitch + Picked wrong voicebox:>
            c_teddy
            \ “... You stayed quiet. That almost mattered.”
            \ “Almost.”
        }
    } ELSE {
        IF s_teddy_right_voice_box {
            // <You snitched + Picked right voicebox:>
            c_teddy
            \ “You chose the right voice... and still couldn’t keep your mouth shut.”
            \ “I remember everything you said.”
        } ELSE {
            // <You snitched + Picked wrong voicebox:>
            c_teddy
            \ “... You talked. And you picked wrong.”
            \ “I have nothing left for you.”
        }
    }

    c_notImplemented
    \ [the screen fades to black after the transformation is complete.]

    HALT
