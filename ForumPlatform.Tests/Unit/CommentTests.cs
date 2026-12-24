using ForumPlatform.Forum.Domain.Entities;

namespace ForumPlatform.Tests.Unit
{
	public class CommentTests
	{
		[Fact]
		public void Reply_to_a_top_level_comment_is_allowed()
		{
			var reply = Comment.CreateReply("text", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), parentDepth: 0);

			Assert.Equal(1, reply.Depth);
		}

		[Fact]
		public void Reply_to_a_reply_is_rejected()
		{
			Assert.Throws<InvalidOperationException>(() =>
				Comment.CreateReply("text", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), parentDepth: 1));
		}
	}
}
