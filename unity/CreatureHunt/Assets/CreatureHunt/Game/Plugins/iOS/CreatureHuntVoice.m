#import <AVFoundation/AVFoundation.h>
#include <stdbool.h>

// The iPad's own voice for the lines of the game. All of this is called from Unity's main thread only.
static AVSpeechSynthesizer* synthesizer = nil;

// Heard in silent mode too, as a child who cannot read has nothing else to go by. The volume buttons still work, and music
// from another app goes on. Unity sets its own category when it starts and when the app comes back, so this is checked each time.
static void BeHeard(void)
{
    AVAudioSession* session = [AVAudioSession sharedInstance];
    if ([session.category isEqualToString:AVAudioSessionCategoryPlayback])
        return;
    NSError* error = nil;
    if (![session setCategory:AVAudioSessionCategoryPlayback withOptions:AVAudioSessionCategoryOptionMixWithOthers error:&error]
        || ![session setActive:YES error:&error])
        NSLog(@"Creature Hunt: the voice may be silent: %@", error);
}

void CreatureHunt_speak(const char* text)
{
    NSString* words = text == NULL ? nil : [NSString stringWithUTF8String:text];
    if (words.length == 0)
        return;
    BeHeard();
    if (synthesizer == nil)
        synthesizer = [[AVSpeechSynthesizer alloc] init];
    if (synthesizer.isSpeaking)
        [synthesizer stopSpeakingAtBoundary:AVSpeechBoundaryImmediate];
    AVSpeechUtterance* utterance = [AVSpeechUtterance speechUtteranceWithString:words];
    utterance.voice = [AVSpeechSynthesisVoice voiceWithLanguage:@"en-US"];
    utterance.rate = AVSpeechUtteranceDefaultSpeechRate * 0.9f;
    [synthesizer speakUtterance:utterance];
}

void CreatureHunt_stopSpeaking(void)
{
    [synthesizer stopSpeakingAtBoundary:AVSpeechBoundaryImmediate];
}

bool CreatureHunt_isSpeaking(void)
{
    return synthesizer.isSpeaking;
}
