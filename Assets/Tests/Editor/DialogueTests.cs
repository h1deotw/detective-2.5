using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// EditMode-тесты логики диалога. Запускаются без запуска игры.
// asmdef здесь намеренно нет: папка Editor попадает в Assembly-CSharp-Editor,
// которая видит и DialogueSO/DialogueGraph, и NUnit (см. InventoryTests.cs).
public class DialogueTests
{
    private readonly List<DialogueSO> _created = new List<DialogueSO>();

    [TearDown]
    public void TearDown()
    {
        foreach (DialogueSO dialogue in _created)
        {
            if (dialogue != null) Object.DestroyImmediate(dialogue);
        }
        _created.Clear();
    }

    private DialogueNode Node(string id, string line, params DialogueChoice[] choices)
    {
        return new DialogueNode(id, line, choices);
    }

    private DialogueChoice Choice(string text, string nextNodeId)
    {
        return new DialogueChoice(text, nextNodeId);
    }

    private DialogueGraph CreateGraph(string startNodeId, params DialogueNode[] nodes)
    {
        var dialogue = ScriptableObject.CreateInstance<DialogueSO>();
        dialogue.Configure("test", startNodeId, nodes);
        _created.Add(dialogue);
        return new DialogueGraph(dialogue);
    }

    private DialogueGraph CreateLinearGraph()
    {
        // start (3 ответа) -> a / b / (пусто -> конец)
        var start = Node("start", "Ты опять. Зачем тебе этот старый склад?",
            Choice("Кто там был вчера ночью?", "a"),
            Choice("Откуда у тебя этот ключ?", "b"),
            Choice("Что с Патриком случилось?", ""));
        var a = Node("a", "Видел человека в плаще, ушёл в сторону доков.");
        var b = Node("b", "Мне его Максу отдать велели.");
        return CreateGraph("start", start, a, b);
    }

    [Test]
    public void Start_OpensStartNode()
    {
        DialogueGraph graph = CreateLinearGraph();

        Assert.IsTrue(graph.IsRunning, "Диалог должен начаться.");
        Assert.AreEqual("start", graph.Current.Id);
        Assert.AreEqual("Ты опять. Зачем тебе этот старый склад?", graph.CurrentLine);
        Assert.AreEqual(3, graph.ChoiceCount);
    }

    [Test]
    public void Choose_MovesToNextNode()
    {
        DialogueGraph graph = CreateLinearGraph();

        Assert.IsTrue(graph.Choose(0));
        Assert.AreEqual("a", graph.Current.Id);
        Assert.AreEqual("Видел человека в плаще, ушёл в сторону доков.", graph.CurrentLine);
    }

    [Test]
    public void DifferentChoices_LeadToDifferentNodes()
    {
        var start = Node("start", "intro",
            Choice("one", "a"),
            Choice("two", "b"));
        var a = Node("a", "line a");
        var b = Node("b", "line b");

        DialogueGraph first = CreateGraph("start", start, a, b);
        first.Choose(0);
        DialogueGraph second = CreateGraph("start", start, a, b);
        second.Choose(1);

        Assert.AreEqual("a", first.Current.Id);
        Assert.AreEqual("b", second.Current.Id);
        Assert.AreNotEqual(first.CurrentLine, second.CurrentLine);
    }

    [Test]
    public void FinalNode_IsFinished()
    {
        DialogueGraph graph = CreateLinearGraph();
        graph.Choose(0);

        Assert.IsFalse(graph.Current.HasChoices, "Узел без ответов — финальная реплика.");
        Assert.AreEqual(0, graph.ChoiceCount);
        Assert.IsTrue(graph.IsRunning, "Финальная реплика показывается и ждёт Continue.");

        graph.Continue();
        Assert.IsTrue(graph.IsFinished, "После Continue диалог закрыт.");
        Assert.IsFalse(graph.IsRunning);
    }

    [Test]
    public void EmptyNextNodeId_EndsDialogue()
    {
        DialogueGraph graph = CreateLinearGraph();

        Assert.IsTrue(graph.Choose(2), "Ответ без следующего узла завершает диалог.");
        Assert.IsFalse(graph.IsRunning);
        Assert.IsTrue(graph.IsFinished);
        Assert.AreEqual(string.Empty, graph.CurrentLine);
    }

    [Test]
    public void Choose_InvalidIndex_Fails_AndKeepsCurrentNode()
    {
        DialogueGraph graph = CreateLinearGraph();

        Assert.IsFalse(graph.Choose(-1), "Отрицательный индекс недопустим.");
        Assert.IsFalse(graph.Choose(3), "Индекс за границей ответов недопустим.");
        Assert.AreEqual("start", graph.Current.Id, "Отказ не должен менять текущий узел.");
    }

    [Test]
    public void Choose_MissingNextNode_EndsDialogue_WithoutThrowing()
    {
        var start = Node("start", "intro", Choice("broken", "nowhere"));
        DialogueGraph graph = CreateGraph("start", start);

        Assert.IsTrue(graph.Choose(0), "Сломанная ссылка — осознанное завершение, а не отказ.");
        Assert.IsFalse(graph.IsRunning);
    }

    [Test]
    public void Choose_OnFinalNode_Fails()
    {
        DialogueGraph graph = CreateLinearGraph();
        graph.Choose(0);

        Assert.IsFalse(graph.Choose(0), "На финальной реплике выбирать нечего.");
    }

    [Test]
    public void EmptyStartNodeId_ProducesEmptyGraph()
    {
        var start = Node("start", "intro", Choice("x", "start"));
        DialogueGraph graph = CreateGraph("missing", start);

        Assert.IsFalse(graph.IsRunning, "Стартового узла нет — диалог не запускается.");
        Assert.IsTrue(graph.IsFinished);
        Assert.AreEqual(0, graph.ChoiceCount);
    }

    [Test]
    public void NullDialogue_DoesNotThrow()
    {
        var graph = new DialogueGraph(null);

        Assert.IsFalse(graph.IsRunning);
        Assert.IsTrue(graph.IsFinished);
        Assert.AreEqual(string.Empty, graph.CurrentLine);
        Assert.IsFalse(graph.Choose(0));
    }

    [Test]
    public void Choices_KeepTextAndTarget()
    {
        DialogueGraph graph = CreateLinearGraph();
        DialogueChoice choice = graph.GetChoice(1);

        Assert.AreEqual("Откуда у тебя этот ключ?", choice.Text);
        Assert.AreEqual("b", choice.NextNodeId);
        Assert.IsNull(graph.GetChoice(5), "Несуществующий ответ — null.");
    }

    [Test]
    public void FullWalk_ThroughAllBranches()
    {
        for (int i = 0; i < 2; i++)
        {
            DialogueGraph graph = CreateLinearGraph();
            Assert.IsTrue(graph.Choose(i));
            Assert.IsNotEmpty(graph.CurrentLine, $"Ветка {i} должна вести к финальной реплике.");
            Assert.IsFalse(graph.Current.HasChoices);
            graph.Continue();
            Assert.IsTrue(graph.IsFinished, $"Ветка {i} завершается после Continue.");
        }
    }
}
