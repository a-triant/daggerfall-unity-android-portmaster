// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2023 Daggerfall Workshop
// Web Site:        http://www.dfworkshop.net
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Source Code:     https://github.com/Interkarma/daggerfall-unity
// Original Author: Numidium
// Contributors:    
// 
// Notes:
//

using UnityEngine;
using System;
using System.Collections.Generic;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.UserInterface;
using System.IO;
using System.Text.RegularExpressions;
using System.Text;
using System.Linq;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.PortableRuntimeV2;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Implements class selection questionnaire
    /// </summary>
    public class CreateCharClassQuestions : DaggerfallPopupWindow
    {
        const string nativeImgName = "CHGN00I0.IMG";
        const string classesFileName = "CLASSES.DAT";
        const string scroll0FileName = "SCRL00I0.GFX";
        const string scroll1FileName = "SCRL01I0.GFX";
        const int questionLines = 2;
        const int questionLineSpace = 9;
        const float questionLeft = 20f;
        const float questionTop = 135f;
        const int questionWidth = 156;
        const int questionHeight = 45;
        const float questionTextScaleSDF = 1.6f;
        const float questionTextScaleClassic = 1.2f;
        const float questionScrollTop = 88f;
        const float questionScrollBaseHeight = 112f;
        const float questionMaxBottomBar = 20f;
        const float questionRollHeight = 16f;
        const int questionTextWidth = 296;
        const int classQuestionsToken = 9000;
        const int classDescriptionsTokenBase = 2100;
        const int questionCount = 10;
        public const byte noClassIndex = 255;
        const float leftTextOffset = 14f;
        const float topTextOffset = 16f;
        const int roguePaletteIndex = 160;
        const int magePaletteIndex = 128;
        const int warriorPaletteIndex = 192;
        const byte constellationBrightnessIncrement = 24;

        ImgFile backgroundImg;
        DFBitmap backgroundBitmap;
        Texture2D nativeTexture;
        byte rogueBlue = 8;
        byte mageBlue = 8;
        byte warriorBlue = 8;
        GfxFile scrollFile0;
        GfxFile scrollFile1;
        List<Texture2D> scrollTextures;
        MultiFormatTextLabel questionLabel = new MultiFormatTextLabel();
        Dictionary<int, string> questionLibrary;
        List<int> questionIndices;
        byte classIndex = noClassIndex;
        byte[] weights = new byte[] { 0, 0, 0 }; // Number of answers that steer class toward mage/rogue/warrior paths
        int questionsAnswered = 0;
        Panel questionScroll = new Panel();
        Panel questionTopRoll;
        Panel questionPaper;
        Panel questionBottomRoll;
        float questionScrollHeight;

        // Right-stick scrolling only exists while the question overflows
        // the parchment; the answer itself always needs DPad + A.
        static readonly ButtonHintSegment[] hintQuestionsScroll =
        {
            new ButtonHintSegment("R-Stick", "Scroll"),
            new ButtonHintSegment("DPad", "Select"),
            new ButtonHintSegment("A", "Answer"),
            new ButtonHintSegment("B", "Back"),
        };
        static readonly ButtonHintSegment[] hintQuestionsFit =
        {
            new ButtonHintSegment("DPad", "Select"),
            new ButtonHintSegment("A", "Answer"),
            new ButtonHintSegment("B", "Back"),
        };

        protected override ButtonHintSegment[] ButtonHintSegmentsOverride
        {
            get
            {
                return questionLabel.Size.y > questionScroll.Size.y - 2f * topTextOffset
                    ? hintQuestionsScroll
                    : hintQuestionsFit;
            }
        }
        Panel textArea = new Panel();
        FLCPlayer rogueAnim = new FLCPlayer();
        FLCPlayer mageAnim = new FLCPlayer();
        FLCPlayer warriorAnim = new FLCPlayer();
        int scrollFrame = 0;
        bool isScrolling = false;
        bool scrollingDown = false;
        bool animPlaying = false;
        FLCPlayer activeAnim;
        float animStartedAt;
        int aIndex = -1;
        int bIndex = -1;
        int cIndex = -1;
        int selectedAnswer = -1;

        public CreateCharClassQuestions(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
        }

        #region Unity
        protected override void Setup()
        {
            if (IsSetup)
                return;

            // Set background
            backgroundImg = new ImgFile(Path.Combine(DaggerfallUnity.Arena2Path, nativeImgName), FileUsage.UseMemory, true);
            backgroundBitmap = backgroundImg.GetDFBitmap(0, 0);
            nativeTexture = new Texture2D(backgroundBitmap.Width, backgroundBitmap.Height, TextureFormat.ARGB32, false);
            if (!nativeTexture)
                throw new Exception("CreateCharClassQuestions: Could not load native texture.");
            nativeTexture.SetPixels32(backgroundImg.GetColor32(backgroundBitmap, 0));
            nativeTexture.Apply(false, true);
            nativeTexture.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            NativePanel.BackgroundTexture = nativeTexture;

            // Load both scroll images as one contiguous list of textures
            scrollFile0 = new GfxFile(Path.Combine(DaggerfallUnity.Instance.Arena2Path, scroll0FileName), FileUsage.UseMemory, true);
            scrollFile1 = new GfxFile(Path.Combine(DaggerfallUnity.Instance.Arena2Path, scroll1FileName), FileUsage.UseMemory, true);
            scrollFile0.Palette = backgroundBitmap.Palette;
            scrollFile1.Palette = backgroundBitmap.Palette;
            scrollTextures = new List<Texture2D>();
            for (int i = 0; i < scrollFile0.frames.Length; i++)
            {
                scrollTextures.Add(TextureReader.CreateFromAPIImage(scrollFile0, 0, i, 0));
                scrollTextures.Last().filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            }
            for (int i = scrollFile0.frames.Length; i < scrollFile0.frames.Length + scrollFile1.frames.Length; i++)
            {
                scrollTextures.Add(TextureReader.CreateFromAPIImage(scrollFile1, 0, i - scrollFile0.frames.Length, 0));
                scrollTextures.Last().filterMode = DaggerfallUI.Instance.GlobalFilterMode;
            }

            // Use the letterbox below the 320x200 UI when the render is 4:3
            // (640x480, 480x360 and similar). On 16:10/16:9 there is no
            // vertical bar and the parchment keeps its base height.
            float uiScale = Mathf.Min(Screen.width / 320f, Screen.height / 200f);
            float bottomBar = 0f;
            if (uiScale > 0f)
            {
                float virtualHeight = Screen.height / uiScale;
                bottomBar = Mathf.Clamp((virtualHeight - 200f) * 0.5f,
                                        0f, questionMaxBottomBar);
            }
            questionScrollHeight = questionScrollBaseHeight + bottomBar;

            // Position scroll image on screen. The parchment is taller and
            // raised so the question uses the full width and most of its
            // height is visible before the answers.
            questionScroll.Position = new Vector2(0, questionScrollTop);
            questionScroll.Size = new Vector2(scrollTextures[0].width, questionScrollHeight);
            questionScroll.Parent = NativePanel;

            // Compose the parchment from three cropped strips so the rolled
            // ends keep their aspect while the flat paper is tall enough for
            // the larger text. BackgroundCroppedRect.y is measured from the
            // bottom of the source texture.
            float textureWidth = scrollTextures[0].width;
            float textureHeight = scrollTextures[0].height;
            questionTopRoll = new Panel
            {
                Position = Vector2.zero,
                Size = new Vector2(textureWidth, questionRollHeight),
                BackgroundTexture = scrollTextures[0],
                BackgroundTextureLayout = BackgroundLayout.Cropped,
                BackgroundCroppedRect = new Rect(0, textureHeight - questionRollHeight,
                                                 textureWidth, questionRollHeight),
                Parent = questionScroll
            };
            questionPaper = new Panel
            {
                Position = new Vector2(0, questionRollHeight),
                Size = new Vector2(textureWidth, questionScrollHeight - questionRollHeight * 2f),
                BackgroundTexture = scrollTextures[0],
                BackgroundTextureLayout = BackgroundLayout.Cropped,
                BackgroundCroppedRect = new Rect(0, questionRollHeight,
                                                 textureWidth,
                                                 textureHeight - questionRollHeight * 2f),
                Parent = questionScroll
            };
            questionBottomRoll = new Panel
            {
                Position = new Vector2(0, questionScrollHeight - questionRollHeight),
                Size = new Vector2(textureWidth, questionRollHeight),
                BackgroundTexture = scrollTextures[0],
                BackgroundTextureLayout = BackgroundLayout.Cropped,
                BackgroundCroppedRect = new Rect(0, 0, textureWidth, questionRollHeight),
                Parent = questionScroll
            };
            questionScroll.Components.Add(questionTopRoll);
            questionScroll.Components.Add(questionPaper);
            questionScroll.Components.Add(questionBottomRoll);

            textArea.Position = new Vector2(leftTextOffset, questionScrollTop + topTextOffset);
            textArea.Size = new Vector2(questionTextWidth, questionScrollHeight - topTextOffset * 2f);
            textArea.Parent = NativePanel;
            NativePanel.Components.Add(textArea);

            // Setup question label
            questionIndices = GetQuestions();
            DisplayQuestion(questionIndices[questionsAnswered]);

            // Handle scrolling
            NativePanel.OnMouseScrollDown += NativePanel_OnMouseScrollDown;
            NativePanel.OnMouseScrollUp += NativePanel_OnMouseScrollUp;
            questionScroll.OnMouseDown += QuestionScroll_OnMouseDown;
            questionScroll.OnMouseUp += QuestionScroll_OnMouseUp;

            // Setup animations
            rogueAnim.SetTransparentColor(0, 0, 10);
            rogueAnim.TransparencyEnabled = true;
            rogueAnim.Load("ROGUE.CEL");
            rogueAnim.Size = new Vector2(rogueAnim.FLCFile.Header.Width, rogueAnim.FLCFile.Header.Height);
            rogueAnim.Position = new Vector2(1f, 1f);
            rogueAnim.BackgroundColor = Color.clear;
            rogueAnim.OnAnimEnd += CEL_OnAnimEnd;
            mageAnim.SetTransparentColor(0, 0, 10);
            mageAnim.TransparencyEnabled = true;
            mageAnim.Load("MAGE.CEL");
            mageAnim.Size = new Vector2(mageAnim.FLCFile.Header.Width, mageAnim.FLCFile.Header.Height);
            mageAnim.Position = new Vector2(79f, 1f);
            mageAnim.BackgroundColor = Color.clear;
            mageAnim.OnAnimEnd += CEL_OnAnimEnd;
            warriorAnim.SetTransparentColor(0, 0, 10);
            warriorAnim.TransparencyEnabled = true;
            warriorAnim.Load("WARRIOR.CEL");
            warriorAnim.Size = new Vector2(warriorAnim.FLCFile.Header.Width, warriorAnim.FLCFile.Header.Height);
            warriorAnim.Position = new Vector2(110f, 1f);
            warriorAnim.BackgroundColor = Color.clear;
            warriorAnim.OnAnimEnd += CEL_OnAnimEnd;
            rogueAnim.Loop = mageAnim.Loop = warriorAnim.Loop = false;
            NativePanel.Components.Add(rogueAnim);
            NativePanel.Components.Add(mageAnim);
            NativePanel.Components.Add(warriorAnim);

            // The parchment is foreground UI: add it after the three
            // constellation animations so the raised top roll covers their
            // overlapping lower rows instead of being painted over.
            NativePanel.Components.Add(questionScroll);

            IsSetup = true;
        }

        public override void Update()
        {
            base.Update();

            // Never let a stalled constellation animation lock the question
            // screen. A normal animation ends through CEL_OnAnimEnd first.
            if (animPlaying && Time.realtimeSinceStartup - animStartedAt > 5f)
            {
                Debug.LogWarning("CreateCharClassQuestions: animation timeout, advancing");
                if (activeAnim != null)
                    activeAnim.BackgroundTexture = null;
                FinishAnswerAnimation();
            }

            // User picked an answer with a key
            if (Input.GetKeyDown(KeyCode.A))
                AnswerAndPlayAnim(0);
            else if (Input.GetKeyDown(KeyCode.B))
                AnswerAndPlayAnim(1);
            else if (Input.GetKeyDown(KeyCode.C))
                AnswerAndPlayAnim(2);

            // Controller: D-pad selects a), b) or c), A confirms.
            if (!animPlaying && questionsAnswered < questionCount)
            {
                if (Input.GetKeyDown(KeyCode.JoystickButton16) ||
                    Input.GetKeyDown(KeyCode.UpArrow))
                {
                    SelectAnswer(selectedAnswer <= 0 ? 0 : selectedAnswer - 1);
                }
                else if (Input.GetKeyDown(KeyCode.JoystickButton17) ||
                         Input.GetKeyDown(KeyCode.DownArrow))
                {
                    SelectAnswer(selectedAnswer < 0
                                     ? 0
                                     : Mathf.Min(2, selectedAnswer + 1));
                }
                if (selectedAnswer >= 0 &&
                    Input.GetKeyDown(KeyCode.JoystickButton0))
                    AnswerAndPlayAnim(selectedAnswer);
            }

            float movement = InputManager.Instance.GetUIScrollMovement();
            if (movement > 0.1f)
                NativePanel_OnMouseScrollDown(null);
            else if (movement < -0.1f)
                NativePanel_OnMouseScrollUp(null);

            // User is scrolling with a mouseclick
            if (isScrolling)
            {
                if (scrollingDown && questionLabel.Position.y + questionLabel.Size.y > questionScroll.Size.y - topTextOffset)
                {
                    scrollFrame = (scrollFrame + 1) % scrollTextures.Count;
                    ApplyScrollFrame();
                    questionLabel.Position = new Vector2(questionLabel.Position.x, questionLabel.Position.y - 1f);
                }
                else if (!scrollingDown && questionLabel.Position.y < topTextOffset)
                {
                    scrollFrame = scrollFrame - 1 < 0 ? scrollTextures.Count - 1 : scrollFrame - 1;
                    ApplyScrollFrame();
                    questionLabel.Position = new Vector2(questionLabel.Position.x, questionLabel.Position.y + 1f);
                }
            }
        }

        public override void Draw()
        {
            base.Draw();
        }
        #endregion Unity

        #region Helper Methods
        private List<int> GetQuestions()
        {
            const int questionStartIndex = 1;
            const int questionCountInclusive = 40;

            int questionInd = 0;
            questionLibrary = new Dictionary<int, string>();

            for (int q = questionStartIndex; q <= questionCountInclusive; q++)
            {
                string key = string.Format("{0}.{1}", classQuestionsToken, q);
                TextFile.Token[] tokens = DaggerfallUnity.Instance.TextProvider.GetRSCTokens(key);
                StringBuilder question = new StringBuilder();
                for (int i = 0; i < tokens.Length; i++)
                {
                    string[] tokenText = Regex.Split(tokens[i].text, @"\d+[.]");
                    if (tokenText.Length > 1) // If true the line contains the expression, which means it is the start of a question.
                        question.AppendLine(tokenText[1]);
                    else
                        question.AppendLine(tokenText[0]);
                }
                questionLibrary.Add(questionInd++, question.ToString());
            }

            Dictionary<int, bool> pickedQuestions = new Dictionary<int, bool>();
            List<int> indices = new List<int>();
            for (int i = 0; i < questionCount; i++)
            {
                int index = UnityEngine.Random.Range(0, questionLibrary.Count);
                while (pickedQuestions.ContainsKey(index)) // Ensure all picked questions are unique.
                {
                    index = (index + 1) % questionLibrary.Count;
                }

                pickedQuestions[index] = true;
                indices.Add(index);
            }

            return indices;
        }

        private void DisplayQuestion(int questionIndex)
        {
            selectedAnswer = -1;
            aIndex = -1;
            bIndex = -1;
            cIndex = -1;
            isScrolling = false;
            scrollingDown = false;
            if (questionLabel != null)
                questionScroll.Components.Remove(questionLabel);
            questionLabel.Clear();
            float questionTextScale = DaggerfallUI.DefaultFont.IsSDFCapable
                ? questionTextScaleSDF
                : questionTextScaleClassic;
            questionLabel = new MultiFormatTextLabel
            {
                Position = new Vector2(leftTextOffset, topTextOffset),
                Size = new Vector2(questionTextWidth, 0f),
                TextColor = Color.black,
                TextScale = questionTextScale,
                WrapText = true,
                WrapWords = true,
                MaxTextWidth = questionTextWidth,
                ShadowPosition = new Vector2(0f, 0f),
                Parent = questionScroll,
                RestrictedRenderAreaCoordinateType = BaseScreenComponent.RestrictedRenderArea_CoordinateType.CustomParent
            };
            questionLabel.RestrictedRenderAreaCustomParent = textArea;
            questionLabel.SetText(BuildQuestionTokens(questionLibrary[questionIndex]).ToArray());
            questionScroll.Components.Add(questionLabel);
            scrollFrame = 0;
            ApplyScrollFrame();
            for (int i = 1; i < questionLabel.TextLabels.Count; i++)
            {
                TextLabel label = questionLabel.TextLabels[i];

                if (label.Text.StartsWith("a)"))
                    aIndex = i;
                else if (label.Text.StartsWith("b)"))
                    bIndex = i;
                else if (label.Text.StartsWith("c)"))
                    cIndex = i;
            }

            // BuildQuestionTokens always emits the paragraph followed by the
            // three answer groups. Fall back to those fixed indices if a text
            // scan ever misses a marker, so the parchment cannot go silent.
            if (aIndex < 0 || bIndex <= aIndex || cIndex <= bIndex)
            {
                if (questionLabel.TextLabels.Count == 4)
                {
                    aIndex = 1;
                    bIndex = 2;
                    cIndex = 3;
                }
            }
            Debug.Log("CreateCharClassQuestions: question=" + questionIndex +
                      " labels=" + questionLabel.TextLabels.Count +
                      " answers=" + aIndex + "/" + bIndex + "/" + cIndex);
            UpdateAnswerHighlight();
        }

        /// <summary>
        /// Joins the question paragraph and each answer into single strings so
        /// the parchment can wrap them to its full width instead of keeping
        /// the short line breaks of the source text.
        /// </summary>
        private static List<TextFile.Token> BuildQuestionTokens(string questionText)
        {
            string[] lines = questionText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            List<string> questionLines = new List<string>();
            List<List<string>> answerLines = new List<List<string>>();
            List<string> currentAnswer = null;

            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line))
                    continue;

                if (line.StartsWith("a)") || line.StartsWith("b)") || line.StartsWith("c)"))
                {
                    currentAnswer = new List<string>();
                    answerLines.Add(currentAnswer);
                }

                if (currentAnswer == null)
                    questionLines.Add(line);
                else
                    currentAnswer.Add(line);
            }

            List<TextFile.Token> tokens = new List<TextFile.Token>();
            tokens.Add(TextFile.CreateTextToken(JoinQuestionLines(questionLines)));
            tokens.Add(TextFile.CreateFormatToken(TextFile.Formatting.NewLine));
            foreach (List<string> answer in answerLines)
            {
                tokens.Add(TextFile.CreateTextToken(JoinQuestionLines(answer)));
                tokens.Add(TextFile.CreateFormatToken(TextFile.Formatting.NewLine));
            }
            return tokens;
        }

        /// <summary>
        /// Joins source lines without adding a space after a hyphenated word,
        /// so "hard-" and "earned" become "hard-earned".
        /// </summary>
        private static string JoinQuestionLines(List<string> lines)
        {
            StringBuilder builder = new StringBuilder();
            foreach (string line in lines)
            {
                if (builder.Length == 0)
                {
                    builder.Append(line);
                    continue;
                }

                if (builder[builder.Length - 1] == '-')
                    builder.Append(line);
                else
                    builder.Append(' ').Append(line);
            }
            return builder.ToString().Trim();
        }

        private bool TryGetAnswerRange(int answer, out int first, out int last)
        {
            first = -1;
            last = -1;
            int count = questionLabel != null ? questionLabel.TextLabels.Count : 0;
            if (count <= 0 || aIndex < 0 || bIndex <= aIndex ||
                cIndex <= bIndex || cIndex >= count)
                return false;
            if (answer == 0)
            {
                first = aIndex;
                last = bIndex;
            }
            else if (answer == 1)
            {
                first = bIndex;
                last = cIndex;
            }
            else if (answer == 2)
            {
                first = cIndex;
                last = count;
            }
            else
            {
                return false;
            }
            return first >= 0 && last > first;
        }

        private void SelectAnswer(int answer)
        {
            if (animPlaying || questionsAnswered >= questionCount)
                return;
            int first, last;
            if (!TryGetAnswerRange(answer, out first, out last))
                return;
            // A pointer click in a scroll band can leave the parchment
            // scrolling by itself. Taking D-pad ownership stops that drag so
            // the selected answer stays where RevealAnswer puts it.
            isScrolling = false;
            scrollingDown = false;
            selectedAnswer = answer;
            UpdateAnswerHighlight();
            RevealAnswer(first, last);
        }

        private void UpdateAnswerHighlight()
        {
            if (questionLabel == null)
                return;
            int first = -1;
            int last = -1;
            bool haveRange = selectedAnswer >= 0 &&
                             TryGetAnswerRange(selectedAnswer, out first, out last);
            for (int i = 0; i < questionLabel.TextLabels.Count; i++)
                questionLabel.TextLabels[i].TextColor =
                    haveRange && i >= first && i < last
                        ? (Color)new Color32(140, 20, 20, 255)
                        : Color.black;
        }

        private void RevealAnswer(int first, int last)
        {
            if (questionLabel == null || first < 0 || last <= first ||
                last > questionLabel.TextLabels.Count)
                return;

            float visibleTop = topTextOffset;
            float visibleBottom = questionScroll.Size.y - topTextOffset;
            float answerTop = questionLabel.Position.y +
                              questionLabel.TextLabels[first].Position.y;
            TextLabel lastLabel = questionLabel.TextLabels[last - 1];
            float answerBottom = questionLabel.Position.y +
                                 lastLabel.Position.y + lastLabel.Size.y;

            float dy = answerBottom > visibleBottom
                ? visibleBottom - answerBottom
                : 0f;
            if (answerTop + dy < visibleTop)
                dy = visibleTop - answerTop;
            questionLabel.Position = new Vector2(questionLabel.Position.x,
                                                 questionLabel.Position.y + dy);
        }

        /// <summary>
        /// Packs weight values into a single uint
        /// </summary>
        private uint WeightsToUint(byte w1, byte w2, byte w3)
        {
            return (uint)(w1 | (w2 << 8) | (w3 << 16));
        }

        /// <summary>
        /// Gets the index of the weights array that a given answer should increment
        /// </summary>
        /// <param name="chosenIndex">The index of the question table</param>
        /// <param name="column">The answer given to the chosen question index</param>
        private int GetWeightIndex(int chosenIndex, int column)
        {
            return answerTable[questionIndices[chosenIndex] * 3 + column];
        }

        private void AnswerAndPlayAnim(int choice)
        {
            if (animPlaying || questionsAnswered == questionCount)
                return;

            int weightIndex = GetWeightIndex(questionsAnswered, choice);
            weights[weightIndex]++;
            Debug.Log("CreateCharClassQuestions: Warrior: " + weights[0] + " Rogue: " + weights[1] + " Mage: " + weights[2]);
            if (questionsAnswered == questionCount - 1) // Final question was answered
            {
                // Compute class index
                FileProxy classFile = new FileProxy(Path.Combine(DaggerfallUnity.Instance.Arena2Path, classesFileName), FileUsage.UseDisk, true);
                if (classFile == null)
                {
                    throw new Exception("CreateCharClassQuestions: Could not load CLASSES.DAT.");
                }
                byte[] classData = classFile.GetBytes();
                int headerIndex = GetHeaderIndex(classData);
                if (headerIndex == -1)
                {
                    throw new Exception("CreateCharClassQuestions: Error reading CLASSES.DAT - could not find a results match. Warrior: " + weights[0] + " Rogue: " + weights[1] + " Mage: " + weights[2]);
                }
                classIndex = GetClassIndex(headerIndex, classData);
            }

            questionsAnswered++;
            animPlaying = true;
            animStartedAt = Time.realtimeSinceStartup;
            activeAnim = null;
            switch (weightIndex)
            {
                case 0:
                    warriorBlue += constellationBrightnessIncrement;
                    activeAnim = warriorAnim;
                    warriorAnim.Start();
                    break;
                case 1:
                    rogueBlue += constellationBrightnessIncrement;
                    activeAnim = rogueAnim;
                    rogueAnim.Start();
                    break;
                case 2:
                    mageBlue += constellationBrightnessIncrement;
                    activeAnim = mageAnim;
                    mageAnim.Start();
                    break;
            }

            DaggerfallUI.Instance.PlayOneShot(SoundClips.Ignite);
        }

        /// <summary>
        /// Determines the class file header offset to the class index that corresponds to the questionnaire results.
        /// </summary>
        /// <param name="classData">A buffer containing the CLASSES.DAT file data.</param>
        /// <returns>The offset to the class file header byte that specifies which class corresponds to the questionnaire results.</returns>
        private int GetHeaderIndex(byte[] classData)
        {
            const byte resultsOffsetStart = 18; // starting offset of results table in CLASSES.DAT
            const byte maxHeaderOffset = 48;
            const byte weightSetsPerClass = 4;
            const byte weightSetLength = 3;
            byte resultsOffset = resultsOffsetStart;

            for (byte i = 0; i < resultsOffsetStart + maxHeaderOffset; i++)
            {
                // Check for results match
                if (WeightsToUint(classData[resultsOffset], classData[resultsOffset + 1], classData[resultsOffset + 2])
                    == WeightsToUint(weights[0], weights[1], weights[2]))
                {
                    return i / weightSetsPerClass;
                }

                resultsOffset += weightSetLength;
            }

            return -1; // Failed to find a match - shouldn't be possible unless the file is corrupted
        }

        /// <summary>
        /// Formats the CLASSES.DAT class index so that it maps to an actual class index.
        /// </summary>
        /// <param name="index">Raw index from classes file.</param>
        /// <param name="data">Classes file buffer.</param>
        /// <returns></returns>
        private byte GetClassIndex(int index, byte[] data)
        {
            // Array used by FALL.EXE is the same as in CLASSES.DAT except bytes 0x04 through 0x11 have their left nibbles zeroed out
            byte r = data[index];
            if (index > 3)
                r &= 0x0F;

            return r;
        }

        private void EndQuestions()
        {
            // Blank out the background
            questionLabel.Clear();
            NativePanel.BackgroundTexture = null;
            ClearScrollFrame();
            // Prompt user to confirm class
            DaggerfallMessageBox confirmDialog = new DaggerfallMessageBox(uiManager,
                                                                          DaggerfallMessageBox.CommonMessageBoxButtons.YesNo,
                                                                          classDescriptionsTokenBase + classIndex,
                                                                          uiManager.TopWindow);
            confirmDialog.OnButtonClick += ConfirmDialog_OnButtonClick;
            uiManager.PushWindow(confirmDialog);
        }
        #endregion Helper Methods

        #region Properties
        public byte ClassIndex
        {
            get { return classIndex; }
        }
        #endregion Properties

        #region Event Handlers
        private void ConfirmDialog_OnButtonClick(DaggerfallMessageBox sender, DaggerfallMessageBox.MessageBoxButtons messageBoxButton)
        {
            if (messageBoxButton == DaggerfallMessageBox.MessageBoxButtons.No)
                classIndex = noClassIndex;
            sender.CloseWindow();
            CloseWindow();
        }

        private void NativePanel_OnMouseScrollDown(BaseScreenComponent sender)
        {
            if (questionLabel.Position.y + questionLabel.Size.y > questionScroll.Size.y - topTextOffset)
            {
                scrollFrame = (scrollFrame + 1) % scrollTextures.Count;
                ApplyScrollFrame();
                questionLabel.Position = new Vector2(questionLabel.Position.x, questionLabel.Position.y - 1f);
            }
        }

        private void NativePanel_OnMouseScrollUp(BaseScreenComponent sender)
        {
            if (questionLabel.Position.y < topTextOffset)
            {
                scrollFrame = scrollFrame - 1 < 0 ? scrollTextures.Count - 1 : scrollFrame - 1;
                ApplyScrollFrame();
                questionLabel.Position = new Vector2(questionLabel.Position.x, questionLabel.Position.y + 1f);
            }
        }

        private void ApplyScrollFrame()
        {
            if (scrollTextures == null || scrollTextures.Count == 0 ||
                questionTopRoll == null || questionPaper == null ||
                questionBottomRoll == null)
                return;

            Texture2D texture = scrollTextures[scrollFrame];
            questionTopRoll.BackgroundTexture = texture;
            questionPaper.BackgroundTexture = texture;
            questionBottomRoll.BackgroundTexture = texture;
        }

        private void ClearScrollFrame()
        {
            if (questionTopRoll != null)
                questionTopRoll.BackgroundTexture = null;
            if (questionPaper != null)
                questionPaper.BackgroundTexture = null;
            if (questionBottomRoll != null)
                questionBottomRoll.BackgroundTexture = null;
        }

        private void QuestionScroll_OnMouseDown(BaseScreenComponent sender, Vector2 position)
        {
            // Once D-pad owns a selection, any A/pointer click confirms that
            // selection. The controller cursor can turn A into a pointer
            // click after the right stick was moved; the scroll bands must
            // not swallow that confirm.
            if (selectedAnswer >= 0)
            {
                AnswerAndPlayAnim(selectedAnswer);
                return;
            }

            // Handle scrolling by clicking
            if (position.y < topTextOffset)
            {
                isScrolling = true;
                scrollingDown = false;
                return;
            }
            else if (position.y > questionScroll.Size.y - topTextOffset)
            {
                isScrolling = true;
                scrollingDown = true;
                return;
            }

            // Handle clicking on answers
            int labelIndex = -1;
            for (int i = 0; i < questionLabel.TextLabels.Count; i++)
            {
                TextLabel label = questionLabel.TextLabels[i];

                // Determine if label was clicked
                if (position.y > questionLabel.Position.y + label.Position.y &&
                    position.y < questionLabel.Position.y + label.Position.y + label.Size.y)
                {
                    labelIndex = i;
                }
            }

            // Determine which answer was picked
            int first, last;
            if (TryGetAnswerRange(0, out first, out last) &&
                labelIndex >= first && labelIndex < last)
                AnswerAndPlayAnim(0);
            else if (TryGetAnswerRange(1, out first, out last) &&
                     labelIndex >= first && labelIndex < last)
                AnswerAndPlayAnim(1);
            else if (TryGetAnswerRange(2, out first, out last) &&
                     labelIndex >= first && labelIndex < last)
                AnswerAndPlayAnim(2);
        }

        private void QuestionScroll_OnMouseUp(BaseScreenComponent sender, Vector2 position)
        {
            isScrolling = false;
        }

        private void CEL_OnAnimEnd(FLCPlayer player)
        {
            if (!animPlaying || player != activeAnim)
                return;

            player.BackgroundTexture = null;
            FinishAnswerAnimation();
        }

        private void FinishAnswerAnimation()
        {
            animPlaying = false;
            activeAnim = null;
            if (questionsAnswered == questionCount)
                EndQuestions();
            else
            {
                backgroundBitmap.Palette.Set(roguePaletteIndex, 0, 0, rogueBlue);
                backgroundBitmap.Palette.Set(magePaletteIndex, 0, 0, mageBlue);
                backgroundBitmap.Palette.Set(warriorPaletteIndex, 0, 0, warriorBlue);
                nativeTexture = new Texture2D(backgroundBitmap.Width, backgroundBitmap.Height, TextureFormat.ARGB32, false);
                if (!nativeTexture)
                    throw new Exception("CreateCharClassQuestions: Could not load native texture.");
                nativeTexture.SetPixels32(backgroundImg.GetColor32(backgroundBitmap, 0));
                nativeTexture.Apply(false, true);
                nativeTexture.filterMode = DaggerfallUI.Instance.GlobalFilterMode;
                NativePanel.BackgroundTexture = nativeTexture;
                DisplayQuestion(questionIndices[questionsAnswered]);
            }
        }
        #endregion Event Handlers

        #region Data
        /*
         * This table determines the path that each answer corresponds to.
         * Each row has three columns - one for each answer (a, b, c).
         * Possible values are 00 (Warrior), 01 (Rogue), and 02 (Mage).
         * Ripped from FALL.EXE v1.07.213 at offset 0x0059820C.
         */
        readonly byte[] answerTable = {     00, 02, 01,
                                            00, 02, 01,
                                            00, 01, 02,
                                            02, 00, 01,
                                            00, 01, 02,
                                            01, 00, 02,
                                            00, 01, 02,
                                            02, 00, 01,
                                            00, 02, 01,
                                            00, 01, 02,
                                            00, 01, 02,
                                            00, 01, 02,
                                            00, 02, 01,
                                            00, 01, 02,
                                            01, 00, 02,
                                            01, 02, 00,
                                            02, 00, 01,
                                            01, 00, 02,
                                            00, 01, 02,
                                            02, 00, 01,
                                            01, 00, 02,
                                            00, 01, 02,
                                            00, 02, 01,
                                            02, 01, 00,
                                            01, 00, 02,
                                            00, 02, 01,
                                            02, 01, 00,
                                            02, 00, 01,
                                            02, 01, 00,
                                            02, 01, 00,
                                            02, 00, 01,
                                            01, 00, 02,
                                            00, 02, 01,
                                            02, 01, 00,
                                            01, 02, 00,
                                            02, 00, 01,
                                            02, 00, 01,
                                            01, 02, 00,
                                            00, 01, 02,
                                            01, 02, 00 };
        #endregion Data
    }
}
