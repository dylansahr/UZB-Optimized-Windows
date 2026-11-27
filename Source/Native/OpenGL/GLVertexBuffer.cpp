
#include "Precomp.h"
#include "GLVertexBuffer.h"
#include "GLShader.h"
#include "GLRenderDevice.h"

GLuint GLSharedVertexBuffer::GetBuffer()
{
	if (mBuffer == 0)
		glGenBuffers(1, &mBuffer);
	return mBuffer;
}

GLuint GLSharedVertexBuffer::GetVAO()
{
	if (!mVAO)
	{
		glGenVertexArrays(1, &mVAO);
		glBindVertexArray(mVAO);
		glBindBuffer(GL_ARRAY_BUFFER, GetBuffer());
		if (Format == VertexFormat::Flat)
			SetupFlatVAO();
		else
			SetupWorldVAO();
		glBindBuffer(GL_ARRAY_BUFFER, 0);
	}
	return mVAO;
}

void GLSharedVertexBuffer::SetupFlatVAO()
{
	glEnableVertexAttribArray((int)DeclarationUsage::Position);
	glEnableVertexAttribArray((int)DeclarationUsage::Color);
	glEnableVertexAttribArray((int)DeclarationUsage::TextureCoordinate);
	glVertexAttribPointer((int)DeclarationUsage::Position, 3, GL_FLOAT, GL_FALSE, VertexBuffer::FlatStride, (const void*)0);
	glVertexAttribPointer((int)DeclarationUsage::Color, GL_BGRA, GL_UNSIGNED_BYTE, GL_TRUE, VertexBuffer::FlatStride, (const void*)12);
	glVertexAttribPointer((int)DeclarationUsage::TextureCoordinate, 2, GL_FLOAT, GL_FALSE, VertexBuffer::FlatStride, (const void*)16);
}

void GLSharedVertexBuffer::SetupWorldVAO()
{
	glEnableVertexAttribArray((int)DeclarationUsage::Position);
	glEnableVertexAttribArray((int)DeclarationUsage::Color);
	glEnableVertexAttribArray((int)DeclarationUsage::TextureCoordinate);
	glEnableVertexAttribArray((int)DeclarationUsage::Normal);
	glVertexAttribPointer((int)DeclarationUsage::Position, 3, GL_FLOAT, GL_FALSE, VertexBuffer::WorldStride, (const void*)0);
	glVertexAttribPointer((int)DeclarationUsage::Color, GL_BGRA, GL_UNSIGNED_BYTE, GL_TRUE, VertexBuffer::WorldStride, (const void*)12);
	glVertexAttribPointer((int)DeclarationUsage::TextureCoordinate, 2, GL_FLOAT, GL_FALSE, VertexBuffer::WorldStride, (const void*)16);
	glVertexAttribPointer((int)DeclarationUsage::Normal, 3, GL_FLOAT, GL_FALSE, VertexBuffer::WorldStride, (const void*)24);
}


GLVertexBuffer::~GLVertexBuffer()
{
	Finalize();
}

void GLVertexBuffer::Finalize()
{
	if (Device)
	{
		Device->mSharedVertexBuffers[(int)Format]->VertexBuffers.erase(ListIt);
		Device = nullptr;
	}
}
