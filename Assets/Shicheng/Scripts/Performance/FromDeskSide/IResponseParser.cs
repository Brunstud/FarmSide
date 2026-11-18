using System.Collections.Generic;

namespace DeskSide.Dialogue
{
    /// <summary>
    /// 解析后的一段回复：一句可以直接显示 / 朗读的文本，加上这句话生效时的情绪和要触发的动作。
    /// </summary>
    public sealed class ResponseSegment
    {
        /// <summary>去掉所有标签后的文本（一句话或一个分句）。可能为空字符串（只有标签、没有文字时）。</summary>
        public string Text = "";

        /// <summary>
        /// 这段文本对应的情绪标签（不带方括号，小写），取值见 ExpressionController.Tags：
        /// neutral / joy / fun / sad / angry / surprised / shy / think。
        /// 情绪会延续：没有出现新的情绪标签时沿用上一段的值；整轮回复的初始值是 "neutral"。
        /// </summary>
        public string Emotion = "neutral";

        /// <summary>
        /// 这段文本开始时要触发的动作标签（不带方括号，小写，按出现顺序）：
        /// wave / nod / shake / bow / clap / think_pose。没有则为空列表。
        /// 用 AnimationCatalog.TryGetActionForTag 换成 ActionController.PlayAction 的参数。
        /// </summary>
        public List<string> Actions = new List<string>();
    }

    /// <summary>
    /// 流式回复解析器。Step 2 实现文本切分，Step 3 接上表情和动作。
    /// 把大模型的增量文本切成 <see cref="ResponseSegment"/>，并把标签从正文里剥离。
    ///
    /// <para><b>标签协议</b>（写在人设的 system 消息里，让模型遵守）：</para>
    /// <list type="bullet">
    /// <item>情绪：[neutral] [joy] [fun] [sad] [angry] [surprised] [shy] [think] —— 从出现的位置起生效，直到下一个情绪标签。</item>
    /// <item>动作：[wave] [nod] [shake] [bow] [clap] [think_pose] —— 一次性，在它所在的那一段开始时触发。</item>
    /// <item>标签大小写不敏感；不认识的 [xxx] 一律丢弃，不显示、不朗读。</item>
    /// </list>
    ///
    /// <para><b>约定：</b></para>
    /// <list type="bullet">
    /// <item>有状态、非线程安全：每轮回复开始前调 <see cref="Reset"/>，之后按顺序 <see cref="Feed"/>，结束时调 <see cref="Flush"/>。</item>
    /// <item>增量可能在任意位置断开（包括把 "[jo" 和 "y]" 拆开）：未闭合的 "[" 要留在缓冲里等下一段。</item>
    /// <item>按句末标点切分（。！？!?…\n，以及后面跟空白的 "."）；标点留在前一段的 Text 末尾。</item>
    /// <item>返回的列表只包含本次调用新完成的段，按顺序；没有则返回空列表，不返回 null。</item>
    /// </list>
    /// </summary>
    public interface IResponseParser
    {
        /// <summary>开始新一轮回复：清空缓冲，情绪回到 "neutral"。</summary>
        void Reset();

        /// <summary>
        /// 喂入一段增量文本。
        /// </summary>
        /// <param name="delta">ILlmClient.StreamChatAsync 的 onDelta 给出的原始文本。</param>
        /// <returns>本次新完成的段（可能为空列表）。</returns>
        IReadOnlyList<ResponseSegment> Feed(string delta);

        /// <summary>
        /// 回复结束：把缓冲里剩下的内容（没有句末标点的尾巴）作为最后一段输出。
        /// </summary>
        /// <returns>剩余的段（可能为空列表）。</returns>
        IReadOnlyList<ResponseSegment> Flush();
    }
}
